using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Infrastructure.Connectors.Runtime;

/// <summary>
/// DelegatingHandler del client nominato "Scraper" (scraper legacy). Se il runner ha impostato un
/// <see cref="ConnectorRunContext"/> applica la policy della fonte: User-Agent fisso (Browser) o onesto, rate limit
/// per host, robots.txt (ReportOnly: solo log; Respect: ConnectorException Blocked). Senza contesto e' pass-through,
/// quindi i flussi legacy non ancora migrati al runner restano invariati.
/// </summary>
public sealed class PoliteHttpHandler(
    RobotsService robots, HostThrottle throttle, ScrapingOptions options, ILogger<PoliteHttpHandler> logger)
    : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var policy = ConnectorRunContext.Current;
        if (policy is null || request.RequestUri is not { } url)
            return await base.SendAsync(request, ct);

        var ua = policy.UserAgentPolicy == UserAgentPolicy.Browser ? options.BrowserUserAgent : options.UserAgent;
        request.Headers.Remove("User-Agent");
        request.Headers.TryAddWithoutValidation("User-Agent", ua);

        var delay = TimeSpan.FromMilliseconds(policy.MinDelayMs ?? options.MinDelayPerHostMs);
        if (policy.RobotsPolicy != RobotsPolicy.Ignore && url.AbsolutePath != "/robots.txt")
        {
            var txt = await robots.GetAsync(url, ua, ct);
            if (!txt.IsAllowed(url.PathAndQuery, PoliteFetcher.RobotsAgentToken))
            {
                if (policy.RobotsPolicy == RobotsPolicy.Respect)
                    throw new ConnectorException(ConnectorFailureKind.Blocked, $"Bloccato da robots.txt ({url.Host})");
                logger.LogWarning("robots.txt vieterebbe {Url} (fonte {Source}, ReportOnly)", url, policy.SourceName);
            }
            if (txt.CrawlDelaySeconds(PoliteFetcher.RobotsAgentToken) is { } crawl)
            {
                var capped = TimeSpan.FromSeconds(Math.Min(crawl, options.CrawlDelayCapSeconds));
                if (capped > delay) delay = capped;
            }
        }

        using var lease = await throttle.AcquireAsync(url.Host, delay, ct);
        return await base.SendAsync(request, ct);
    }
}
