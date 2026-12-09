using System.Net;
using System.Security.Authentication;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Infrastructure.Connectors.Runtime;

/// <summary>
/// IPoliteFetcher: unico accesso alla rete dei connettori. Applica robots.txt (secondo RobotsPolicy), crawl-delay,
/// ritardo e concorrenza per host, User-Agent (Honest/Browser fisso), redirect manuali (max N, ogni salto riverifica
/// robots), 429/503 con Retry-After entro un tetto, retry per errori transitori, tetti di dimensione, blocco di
/// destinazioni private (al connect) e TLS mai aggirato (errore TLS = ConnectorException(Tls), senza retry).
/// Un'istanza per fonte/run (creata da <see cref="PoliteFetcherFactory"/>); robots e throttle sono condivisi.
/// </summary>
public sealed class PoliteFetcher(
    IHttpClientFactory httpFactory,
    RobotsService robots,
    HostThrottle throttle,
    ScrapingOptions options,
    TimeProvider clock,
    ILogger logger,
    ConnectorRunPolicy policy) : IPoliteFetcher
{
    public const string RobotsAgentToken = "CastingRadar";

    private string UserAgent => policy.UserAgentPolicy == UserAgentPolicy.Browser ? options.BrowserUserAgent : options.UserAgent;
    private TimeSpan BaseDelay => TimeSpan.FromMilliseconds(policy.MinDelayMs ?? options.MinDelayPerHostMs);

    public Task<FetchResponse> GetAsync(Uri url, FetchOptions? o = null, CancellationToken ct = default) =>
        ExecuteAsync(() => new HttpRequestMessage(HttpMethod.Get, url), url, o, streaming: false, BufferAsync, ct);

    public Task<FetchResponse> SendAsync(HttpRequestMessage request, FetchOptions? o = null, CancellationToken ct = default)
    {
        var url = request.RequestUri ?? throw new ArgumentException("RequestUri obbligatoria", nameof(request));
        var first = true;
        var isGet = request.Method == HttpMethod.Get;
        // Un HttpRequestMessage non e' riutilizzabile: per GET i retry/redirect usano una copia (metodo, URL, header);
        // per gli altri metodi (POST json/multipart) nessun retry ne' redirect.
        return ExecuteAsync(() =>
        {
            if (first) { first = false; return request; }
            var copy = new HttpRequestMessage(HttpMethod.Get, request.RequestUri);
            foreach (var h in request.Headers) copy.Headers.TryAddWithoutValidation(h.Key, h.Value);
            return copy;
        }, url, o, streaming: false, BufferAsync, ct, repeatable: isGet);
    }

    public async Task<Stream> OpenReadAsync(Uri url, FetchOptions? o = null, CancellationToken ct = default) =>
        await ExecuteAsync(() => new HttpRequestMessage(HttpMethod.Get, url), url, o, streaming: true, OpenStreamAsync, ct);

    public async Task<string> DownloadToTempFileAsync(Uri url, long maxBytes, CancellationToken ct = default)
    {
        await using var source = await OpenReadAsync(url, new FetchOptions { MaxResponseBytes = maxBytes }, ct);
        var dir = options.TempDirectory ?? Path.GetTempPath();
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"castingradar-{Guid.NewGuid():N}.tmp");
        try
        {
            await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            var buffer = new byte[81920];
            long total = 0;
            int n;
            while ((n = await source.ReadAsync(buffer, ct)) > 0)
            {
                total += n;
                if (total > maxBytes) throw new ConnectorException(ConnectorFailureKind.Parse, "Download oltre il limite di dimensione");
                await file.WriteAsync(buffer.AsMemory(0, n), ct);
            }
            return path;
        }
        catch
        {
            TryDelete(path);
            throw;
        }
    }

    // ---- consumo della risposta ----

    private async Task<FetchResponse> BufferAsync(HttpResponseMessage resp, FetchOptions? o, CancellationToken ct)
    {
        var max = o?.MaxResponseBytes ?? options.MaxResponseBytes;
        var headers = Headers(resp);
        if ((int)resp.StatusCode == 304) return new FetchResponse(304, null, headers);
        if (resp.Content.Headers.ContentLength is { } len && len > max)
            throw new ConnectorException(ConnectorFailureKind.Parse, "Risposta oltre il limite di dimensione");
        try
        {
            await resp.Content.LoadIntoBufferAsync(max, ct);
        }
        catch (HttpRequestException ex) when (ex.InnerException is not null || ex.Message.Contains("buffer", StringComparison.OrdinalIgnoreCase))
        {
            throw new ConnectorException(ConnectorFailureKind.Parse, "Risposta oltre il limite di dimensione", ex);
        }
        string body;
        try { body = await resp.Content.ReadAsStringAsync(ct); }
        catch (InvalidOperationException) { body = System.Text.Encoding.UTF8.GetString(await resp.Content.ReadAsByteArrayAsync(ct)); }
        return new FetchResponse((int)resp.StatusCode, body, headers);
    }

    private static async Task<Stream> OpenStreamAsync(HttpResponseMessage resp, FetchOptions? o, CancellationToken ct)
    {
        if (!resp.IsSuccessStatusCode)
            throw new ConnectorException(ConnectorFailureKind.Http, $"HTTP {(int)resp.StatusCode}");
        var s = await resp.Content.ReadAsStreamAsync(ct);
        return new ResponseOwningStream(s, resp);
    }

    private static IReadOnlyDictionary<string, string> Headers(HttpResponseMessage resp)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var h in resp.Headers) d[h.Key] = string.Join(", ", h.Value);
        foreach (var h in resp.Content.Headers) d[h.Key] = string.Join(", ", h.Value);
        return d;
    }

    // ---- nucleo: robots, throttle, redirect, retry ----

    private async Task<T> ExecuteAsync<T>(
        Func<HttpRequestMessage> createRequest, Uri start, FetchOptions? o, bool streaming,
        Func<HttpResponseMessage, FetchOptions?, CancellationToken, Task<T>> consume, CancellationToken ct,
        bool repeatable = true)
    {
        var url = start;
        var client = httpFactory.CreateClient(RobotsService.ClientName);

        for (var hop = 0; hop <= options.MaxRedirects; hop++)
        {
            if (url.Scheme is not ("http" or "https"))
                throw new ConnectorException(ConnectorFailureKind.Config, $"Schema non supportato: {url.Scheme}");

            var delay = await CheckRobotsAsync(url, ct);
            var attempt = 0;
            var retryAfterUsed = false;

            while (true)
            {
                using var lease = await throttle.AcquireAsync(url.Host, delay, ct);
                HttpResponseMessage? resp = null;
                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    timeout.CancelAfter(TimeSpan.FromSeconds(options.RequestTimeoutSeconds));

                    using var req = createRequest();
                    Prepare(req, url, o);
                    resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                    var code = (int)resp.StatusCode;

                    if (code is 301 or 302 or 303 or 307 or 308 && resp.Headers.Location is { } loc)
                    {
                        if (!repeatable) throw new ConnectorException(ConnectorFailureKind.Http, $"HTTP {code} (redirect non seguito)");
                        url = loc.IsAbsoluteUri ? loc : new Uri(url, loc);
                        resp.Dispose();
                        break; // prossimo salto (riverifica robots)
                    }

                    if (code is 429 or 503 && !retryAfterUsed && TryRetryAfter(resp, out var wait)
                        && wait <= TimeSpan.FromSeconds(options.MaxRetryAfterSeconds) && repeatable)
                    {
                        retryAfterUsed = true;
                        resp.Dispose();
                        lease.Dispose();
                        await Task.Delay(wait, clock, ct);
                        continue;
                    }

                    if (code is 408 or 500 or 502 or 504 && attempt < options.MaxRetries && repeatable)
                    {
                        attempt++;
                        resp.Dispose();
                        lease.Dispose();
                        await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt)), clock, ct);
                        continue;
                    }

                    var result = await consume(resp, o, timeout.Token);
                    if (!streaming) resp.Dispose();
                    return result;
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    resp?.Dispose();
                    throw;
                }
                catch (Exception ex)
                {
                    resp?.Dispose();
                    var mapped = Map(ex);
                    var transient = mapped.Kind is ConnectorFailureKind.Http or ConnectorFailureKind.Timeout
                        && ex is not ConnectorException;
                    if (transient && repeatable && attempt < options.MaxRetries)
                    {
                        attempt++;
                        logger.LogDebug("Errore transitorio su {Host} ({Msg}), tentativo {N}", url.Host, mapped.Message, attempt);
                        lease.Dispose();
                        await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt)), clock, ct);
                        continue;
                    }
                    if (ReferenceEquals(mapped, ex)) throw;
                    throw mapped;
                }
            }
        }
        throw new ConnectorException(ConnectorFailureKind.Http, $"Troppi redirect (massimo {options.MaxRedirects})");
    }

    /// <summary>Applica la policy robots e restituisce il ritardo per host (max tra base e crawl-delay, con tetto).</summary>
    private async Task<TimeSpan> CheckRobotsAsync(Uri url, CancellationToken ct)
    {
        if (policy.RobotsPolicy == RobotsPolicy.Ignore || url.AbsolutePath == "/robots.txt") return BaseDelay;

        var txt = await robots.GetAsync(url, UserAgent, ct);
        if (!txt.IsAllowed(url.PathAndQuery, RobotsAgentToken))
        {
            if (policy.RobotsPolicy == RobotsPolicy.Respect)
                throw new ConnectorException(ConnectorFailureKind.Blocked, $"Bloccato da robots.txt ({url.Host})");
            logger.LogWarning("robots.txt vieterebbe {Url} (fonte {Source}, ReportOnly)", url, policy.SourceName);
        }

        var crawl = txt.CrawlDelaySeconds(RobotsAgentToken);
        if (crawl is null) return BaseDelay;
        var capped = TimeSpan.FromSeconds(Math.Min(crawl.Value, options.CrawlDelayCapSeconds));
        return capped > BaseDelay ? capped : BaseDelay;
    }

    private void Prepare(HttpRequestMessage req, Uri url, FetchOptions? o)
    {
        if (req.RequestUri != url) req.RequestUri = url;
        req.Headers.Remove("User-Agent");
        req.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        if (o?.Accept is { } accept) req.Headers.TryAddWithoutValidation("Accept", accept);
        else if (!req.Headers.Contains("Accept")) req.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,application/json;q=0.9,*/*;q=0.8");
        if (!req.Headers.Contains("Accept-Language")) req.Headers.TryAddWithoutValidation("Accept-Language", "it-IT,it;q=0.9,en;q=0.8");
        if (o?.IfNoneMatch is { } etag) req.Headers.TryAddWithoutValidation("If-None-Match", etag);
        if (o?.IfModifiedSince is { } ims) req.Headers.TryAddWithoutValidation("If-Modified-Since", ims);
        if (o?.Headers is { } extra)
            foreach (var (k, v) in extra)
                if (!k.Equals("User-Agent", StringComparison.OrdinalIgnoreCase)) req.Headers.TryAddWithoutValidation(k, v);
    }

    private bool TryRetryAfter(HttpResponseMessage resp, out TimeSpan wait)
    {
        wait = TimeSpan.Zero;
        var ra = resp.Headers.RetryAfter;
        if (ra is null) return false;
        if (ra.Delta is { } d) { wait = d; return true; }
        if (ra.Date is { } date) { wait = date - clock.GetUtcNow(); if (wait < TimeSpan.Zero) wait = TimeSpan.Zero; return true; }
        return false;
    }

    /// <summary>Traduce le eccezioni di rete in ConnectorException. TLS non e' mai ritentato ne' aggirato.</summary>
    internal static ConnectorException Map(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException!)
        {
            if (e is ConnectorException ce) return ce;
            if (e is AuthenticationException) return new ConnectorException(ConnectorFailureKind.Tls, "Certificato TLS non valido", ex);
            if (e.InnerException is null) break;
        }
        return ex switch
        {
            TaskCanceledException or OperationCanceledException => new ConnectorException(ConnectorFailureKind.Timeout, "Timeout", ex),
            HttpRequestException { StatusCode: { } sc } => new ConnectorException(ConnectorFailureKind.Http, $"HTTP {(int)sc}", ex),
            HttpRequestException => new ConnectorException(ConnectorFailureKind.Http, "Endpoint non raggiungibile", ex),
            _ => new ConnectorException(ConnectorFailureKind.Http, ex.Message.Length > 200 ? ex.Message[..200] : ex.Message, ex),
        };
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    /// <summary>Stream che rilascia anche la HttpResponseMessage alla chiusura.</summary>
    private sealed class ResponseOwningStream(Stream inner, HttpResponseMessage response) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) => inner.ReadAsync(buffer, ct);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct) => inner.ReadAsync(buffer, offset, count, ct);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            if (disposing) { inner.Dispose(); response.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
