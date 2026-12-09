using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Infrastructure.Connectors.Runtime;

/// <summary>
/// robots.txt per host con cache (singleton, 24 h). 2xx = regole; 4xx = tutto consentito; 5xx/timeout/rete =
/// trattato come divieto (RFC 9309), con cache breve per ritentare presto.
/// </summary>
public sealed class RobotsService(
    IHttpClientFactory httpFactory, HostThrottle throttle, ScrapingOptions options, TimeProvider clock,
    ILogger<RobotsService> logger)
{
    public const string ClientName = "Polite";
    private static readonly TimeSpan FailureTtl = TimeSpan.FromMinutes(10);

    private sealed record Entry(RobotsTxt Robots, DateTimeOffset Expires);

    private readonly ConcurrentDictionary<string, Entry> _cache = new();
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

    public async Task<RobotsTxt> GetAsync(Uri url, string userAgent, CancellationToken ct)
    {
        var key = $"{url.Scheme}://{url.Authority}".ToLowerInvariant();
        if (_cache.TryGetValue(key, out var hit) && hit.Expires > clock.GetUtcNow()) return hit.Robots;

        var gate = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            if (_cache.TryGetValue(key, out hit) && hit.Expires > clock.GetUtcNow()) return hit.Robots;
            var (robots, ttl) = await FetchAsync(new Uri($"{url.Scheme}://{url.Authority}/robots.txt"), userAgent, ct);
            _cache[key] = new Entry(robots, clock.GetUtcNow() + ttl);
            return robots;
        }
        finally { gate.Release(); }
    }

    private async Task<(RobotsTxt, TimeSpan)> FetchAsync(Uri robotsUrl, string userAgent, CancellationToken ct)
    {
        var ok = TimeSpan.FromHours(Math.Max(1, options.RobotsCacheHours));
        try
        {
            var client = httpFactory.CreateClient(ClientName);
            var current = robotsUrl;
            for (var hop = 0; hop <= 5; hop++)
            {
                using var lease = await throttle.AcquireAsync(current.Host, TimeSpan.FromMilliseconds(options.MinDelayPerHostMs), ct);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(options.RequestTimeoutSeconds));
                using var req = new HttpRequestMessage(HttpMethod.Get, current);
                req.Headers.TryAddWithoutValidation("User-Agent", userAgent);
                using var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                var code = (int)resp.StatusCode;

                if (code is >= 300 and < 400 && resp.Headers.Location is { } loc)
                {
                    current = loc.IsAbsoluteUri ? loc : new Uri(current, loc);
                    if (current.Scheme is not ("http" or "https")) break;
                    continue;
                }
                if (code is >= 200 and < 300)
                {
                    await resp.Content.LoadIntoBufferAsync(RobotsTxt.MaxBytes, timeout.Token);
                    return (RobotsTxt.Parse(await resp.Content.ReadAsStringAsync(timeout.Token)), ok);
                }
                if (code is >= 400 and < 500) return (RobotsTxt.AllowAll, ok);
                break; // 5xx e altro
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            // Destinazione privata/non consentita: errore esplicito, non "vietato da robots.txt".
            if (PoliteFetcher.Map(ex) is { Kind: Application.Connectors.ConnectorFailureKind.Blocked } blocked) throw blocked;
            logger.LogWarning("robots.txt di {Host} non raggiungibile ({Error}): trattato come divieto", robotsUrl.Host, ex.Message);
        }
        return (RobotsTxt.DisallowAll, FailureTtl);
    }
}
