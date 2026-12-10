using System.Net;
using System.Text;
using CastingRadar.Application.Connectors;

namespace CastingRadar.Infrastructure.Tests.Connectors.TestKit;

/// <summary>Risposta preconfezionata: byte grezzi (per testare encoding non UTF-8), stato e header.</summary>
public sealed record FixtureResponse(int StatusCode, byte[] Bytes, IReadOnlyDictionary<string, string> Headers)
{
    private static readonly IReadOnlyDictionary<string, string> NoHeaders =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public static FixtureResponse Text(string body, int status = 200, Encoding? encoding = null,
        IReadOnlyDictionary<string, string>? headers = null) =>
        new(status, (encoding ?? Encoding.UTF8).GetBytes(body), headers ?? NoHeaders);

    public static FixtureResponse Binary(byte[] bytes, int status = 200, IReadOnlyDictionary<string, string>? headers = null) =>
        new(status, bytes, headers ?? NoHeaders);

    /// <summary>Legge un file da <c>TestData/</c>.</summary>
    public static FixtureResponse File(string relativePath, int status = 200,
        IReadOnlyDictionary<string, string>? headers = null) =>
        new(status, FixtureFiles.ReadBytes(relativePath), headers ?? NoHeaders);

    public static FixtureResponse Status(int status, IReadOnlyDictionary<string, string>? headers = null) =>
        new(status, [], headers ?? NoHeaders);
}

/// <summary>Richiesta registrata dal fetcher finto.</summary>
public sealed record RecordedRequest(
    HttpMethod Method, Uri Url, FetchOptions? Options, string? Body, IReadOnlyDictionary<string, string> RequestHeaders)
{
    public string? Accept => Options?.Accept;
}

/// <summary>
/// IPoliteFetcher finto per i test dei connettori (design §9.3): mappa URL assoluti (o predicati) su fixture,
/// FALLISCE su URL non previsti (nessuna rete, mai), registra richieste, header e corpo.
/// </summary>
public sealed class FixturePoliteFetcher : IPoliteFetcher
{
    private readonly List<(Func<Uri, HttpRequestMessage?, bool> Match, Func<Uri, HttpRequestMessage?, FixtureResponse> Respond)> _routes = [];
    private readonly List<RecordedRequest> _requests = [];

    public IReadOnlyList<RecordedRequest> Requests => _requests;
    public IEnumerable<Uri> RequestedUrls => _requests.Select(r => r.Url);

    /// <summary>Risposta fissa per un URL esatto (confronto su <c>AbsoluteUri</c>).</summary>
    public FixturePoliteFetcher Map(string url, FixtureResponse response)
    {
        var abs = new Uri(url).AbsoluteUri;
        _routes.Add(((u, _) => u.AbsoluteUri == abs, (_, _) => response));
        return this;
    }

    /// <summary>Sequenza di risposte per lo stesso URL (paginazione/retry): l'ultima si ripete.</summary>
    public FixturePoliteFetcher MapSequence(string url, params FixtureResponse[] responses)
    {
        var abs = new Uri(url).AbsoluteUri;
        var i = 0;
        _routes.Add(((u, _) => u.AbsoluteUri == abs, (_, _) => responses[Math.Min(i++, responses.Length - 1)]));
        return this;
    }

    /// <summary>Risposta calcolata per ogni URL che soddisfa il predicato.</summary>
    public FixturePoliteFetcher Map(Func<Uri, bool> match, Func<Uri, FixtureResponse> respond)
    {
        _routes.Add(((u, _) => match(u), (u, _) => respond(u)));
        return this;
    }

    /// <summary>Con accesso alla richiesta (metodo/corpo/header di una POST).</summary>
    public FixturePoliteFetcher MapRequest(
        Func<Uri, HttpRequestMessage?, bool> match, Func<Uri, HttpRequestMessage?, FixtureResponse> respond)
    {
        _routes.Add((match, respond));
        return this;
    }

    public Task<FetchResponse> GetAsync(Uri url, FetchOptions? options = null, CancellationToken ct = default) =>
        Task.FromResult(ToFetchResponse(Resolve(url, null, options, null)));

    public async Task<FetchResponse> SendAsync(HttpRequestMessage request, FetchOptions? options = null, CancellationToken ct = default)
    {
        var url = request.RequestUri ?? throw new InvalidOperationException("RequestUri mancante");
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
        return ToFetchResponse(Resolve(url, request, options, body));
    }

    public Task<Stream> OpenReadAsync(Uri url, FetchOptions? options = null, CancellationToken ct = default)
    {
        var r = Resolve(url, null, options, null);
        if (r.StatusCode is < 200 or >= 300)
            throw new ConnectorException(ConnectorFailureKind.Http, $"HTTP {r.StatusCode}");
        return Task.FromResult<Stream>(new MemoryStream(r.Bytes, writable: false));
    }

    public Task<string> DownloadToTempFileAsync(Uri url, long maxBytes, CancellationToken ct = default)
    {
        var r = Resolve(url, null, null, null);
        if (r.StatusCode is < 200 or >= 300)
            throw new ConnectorException(ConnectorFailureKind.Http, $"HTTP {r.StatusCode}");
        if (r.Bytes.LongLength > maxBytes)
            throw new ConnectorException(ConnectorFailureKind.Http, $"Download oltre il tetto di {maxBytes} byte");
        var path = Path.Combine(Path.GetTempPath(), $"fixture-{Guid.NewGuid():N}.tmp");
        File.WriteAllBytes(path, r.Bytes);
        return Task.FromResult(path);
    }

    private FixtureResponse Resolve(Uri url, HttpRequestMessage? request, FetchOptions? options, string? body)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (options?.Headers is { } h) foreach (var kv in h) headers[kv.Key] = kv.Value;
        if (options?.Accept is { } a) headers["Accept"] = a;
        if (request is not null)
            foreach (var kv in request.Headers) headers[kv.Key] = string.Join(",", kv.Value);
        _requests.Add(new RecordedRequest(request?.Method ?? HttpMethod.Get, url, options, body, headers));

        foreach (var (match, respond) in _routes)
            if (match(url, request)) return respond(url, request);

        throw new InvalidOperationException(
            $"FixturePoliteFetcher: URL non previsto (nessuna rete nei test): {url.AbsoluteUri}");
    }

    private static FetchResponse ToFetchResponse(FixtureResponse r) =>
        new(r.StatusCode,
            r.StatusCode == (int)HttpStatusCode.NotModified ? null : Encoding.UTF8.GetString(r.Bytes),
            new Dictionary<string, string>(r.Headers, StringComparer.OrdinalIgnoreCase));
}
