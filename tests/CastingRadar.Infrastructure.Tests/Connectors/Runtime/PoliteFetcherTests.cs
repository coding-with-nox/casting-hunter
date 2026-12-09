using System.Net;
using System.Net.Http.Headers;
using System.Text;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.Runtime;
using Microsoft.Extensions.Logging.Abstractions;

namespace CastingRadar.Infrastructure.Tests.Connectors.Runtime;

/// <summary>HttpMessageHandler in-process: risposte per URL assoluto, registro delle richieste. Nessuna rete.</summary>
internal sealed class ScriptedHandler : HttpMessageHandler
{
    private readonly Dictionary<string, List<Func<HttpResponseMessage>>> _routes = new();
    private readonly Dictionary<string, int> _hits = new();
    private readonly List<(Uri Url, string? UserAgent)> _requests = [];

    /// <summary>Gestore per gli host non scriptati (es. il vero SocketsHttpHandler con la guardia SSRF).</summary>
    public HttpMessageInvoker? Fallback { get; set; }

    public IReadOnlyList<(Uri Url, string? UserAgent)> Requests { get { lock (_requests) return _requests.ToArray(); } }
    public IEnumerable<string> RequestedUrls => Requests.Select(r => r.Url.AbsoluteUri);

    public ScriptedHandler Route(string url, params Func<HttpResponseMessage>[] sequence)
    {
        _routes[new Uri(url).AbsoluteUri] = [.. sequence];
        return this;
    }

    public ScriptedHandler Text(string url, string body, int status = 200) =>
        Route(url, () => Make(status, body));

    public ScriptedHandler Redirect(string url, string location, int status = 302) =>
        Route(url, () =>
        {
            var r = new HttpResponseMessage((HttpStatusCode)status);
            r.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
            return r;
        });

    public static HttpResponseMessage Make(int status, string body = "") =>
        new((HttpStatusCode)status) { Content = new StringContent(body, Encoding.UTF8, "text/html") };

    public static HttpResponseMessage WithRetryAfter(int status, TimeSpan delta)
    {
        var r = Make(status);
        r.Headers.RetryAfter = new RetryConditionHeaderValue(delta);
        return r;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var url = request.RequestUri!;
        lock (_requests) _requests.Add((url, request.Headers.UserAgent.ToString()));

        if (_routes.TryGetValue(url.AbsoluteUri, out var seq))
        {
            int i;
            lock (_hits) { _hits.TryGetValue(url.AbsoluteUri, out i); _hits[url.AbsoluteUri] = i + 1; }
            return seq[Math.Min(i, seq.Count - 1)]();
        }
        if (url.AbsolutePath == "/robots.txt" && Fallback is null) return Make(404);
        if (Fallback is not null) return await Fallback.SendAsync(request, ct);
        throw new InvalidOperationException($"URL non previsto dallo script di test: {url}");
    }
}

internal sealed class FetcherHarness
{
    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };
    }

    public ScriptedHandler Handler { get; } = new();
    public AutoAdvanceTimeProvider Clock { get; } = new();
    public ScrapingOptions Options { get; } = new();

    public PoliteFetcher Create(
        RobotsPolicy robots = RobotsPolicy.Respect, UserAgentPolicy ua = UserAgentPolicy.Honest, int? minDelayMs = null)
    {
        var factory = new Factory(Handler);
        var throttle = new HostThrottle(Clock);
        var robotsService = new RobotsService(factory, throttle, Options, Clock, NullLogger<RobotsService>.Instance);
        return new PoliteFetcher(factory, robotsService, throttle, Options, Clock, NullLogger.Instance,
            new ConnectorRunPolicy("Fonte test", robots, ua, minDelayMs));
    }
}

public class PoliteFetcherTests
{
    private const string Page = "https://example.org/bandi";
    private const string Robots = "https://example.org/robots.txt";

    private static Task<FetchResponse> Get(PoliteFetcher f, string url = Page) => f.GetAsync(new Uri(url));

    // ---- robots.txt ----

    [Fact]
    public async Task RobotsAllow_FetchesPage_AfterReadingRobots()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Robots, "User-agent: *\nDisallow: /admin\n").Text(Page, "<html>ok</html>");

        var res = await Get(h.Create());

        Assert.Equal(200, res.StatusCode);
        Assert.Equal("<html>ok</html>", res.Body);
        Assert.Equal([Robots, Page], h.Handler.RequestedUrls);
    }

    [Fact]
    public async Task RobotsDisallow_Respect_ThrowsBlocked_WithoutFetchingPage()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Robots, "User-agent: *\nDisallow: /\n").Text(Page, "non deve essere letta");

        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Get(h.Create(RobotsPolicy.Respect)));

        Assert.Equal(ConnectorFailureKind.Blocked, ex.Kind);
        Assert.DoesNotContain(Page, h.Handler.RequestedUrls);
    }

    [Fact]
    public async Task RobotsDisallow_ReportOnly_StillFetchesPage()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Robots, "User-agent: *\nDisallow: /\n").Text(Page, "contenuto");

        var res = await Get(h.Create(RobotsPolicy.ReportOnly));

        Assert.Equal("contenuto", res.Body);
        Assert.Contains(Page, h.Handler.RequestedUrls);
    }

    [Fact]
    public async Task RobotsIgnore_NeverReadsRobots()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Robots, "User-agent: *\nDisallow: /\n").Text(Page, "contenuto");

        await Get(h.Create(RobotsPolicy.Ignore));

        Assert.Equal([Page], h.Handler.RequestedUrls);
    }

    [Fact]
    public async Task Robots404_MeansAllowAll()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Robots, "non trovato", 404).Text(Page, "ok");

        Assert.Equal("ok", (await Get(h.Create())).Body);
    }

    [Theory]
    [InlineData(500)]
    [InlineData(503)]
    public async Task Robots5xx_IsTreatedAsDisallowAll_ForRespect(int status)
    {
        var h = new FetcherHarness();
        h.Handler.Text(Robots, "errore", status).Text(Page, "ok");

        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Get(h.Create()));

        Assert.Equal(ConnectorFailureKind.Blocked, ex.Kind);
        Assert.DoesNotContain(Page, h.Handler.RequestedUrls);
    }

    [Fact]
    public async Task Robots5xx_ReportOnly_StillFetchesPage()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Robots, "errore", 503).Text(Page, "ok");

        Assert.Equal("ok", (await Get(h.Create(RobotsPolicy.ReportOnly))).Body);
    }

    [Fact]
    public async Task RobotsServedAsHtml200_IsNoDirective_AndPageIsFetched()
    {
        var h = new FetcherHarness();
        h.Handler
            .Text(Robots, "<!DOCTYPE html><html><head><title>Benvenuto</title></head><body><a href=\"http://example.org/\">home</a></body></html>")
            .Text(Page, "ok");

        var res = await Get(h.Create());

        Assert.Equal("ok", res.Body);
        Assert.DoesNotContain(h.Clock.Delays, d => d > TimeSpan.FromSeconds(2)); // nessun crawl-delay
    }

    [Fact]
    public async Task RobotsAreCached_AcrossRequestsOnSameHost()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Robots, "User-agent: *\nDisallow: /x\n").Text(Page, "a").Text("https://example.org/altra", "b");
        var f = h.Create();

        await Get(f);
        await Get(f, "https://example.org/altra");

        Assert.Single(h.Handler.RequestedUrls, Robots);
    }

    [Fact]
    public async Task RobotsFailureCache_ExpiresAndIsRetried()
    {
        var h = new FetcherHarness();
        h.Handler.Route(Robots, () => ScriptedHandler.Make(503), () => ScriptedHandler.Make(404)).Text(Page, "ok");
        var f = h.Create();

        await Assert.ThrowsAsync<ConnectorException>(() => Get(f));
        h.Clock.Advance(TimeSpan.FromMinutes(11)); // oltre la cache breve dei fallimenti (10 minuti)

        Assert.Equal("ok", (await Get(f)).Body);
    }

    [Fact]
    public async Task Redirect_RechecksRobotsOnEveryHop()
    {
        var h = new FetcherHarness();
        h.Handler
            .Text(Robots, "User-agent: *\nDisallow: /private\n")
            .Redirect("https://example.org/start", "/private/page")
            .Text("https://example.org/private/page", "segreto");

        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Get(h.Create(), "https://example.org/start"));

        Assert.Equal(ConnectorFailureKind.Blocked, ex.Kind);
        Assert.DoesNotContain("https://example.org/private/page", h.Handler.RequestedUrls);
    }

    // ---- crawl-delay e rate limit ----

    [Fact]
    public async Task RateLimit_SecondRequestSameHost_WaitsDefaultDelay()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Page, "a").Text("https://example.org/due", "b");
        var f = h.Create(RobotsPolicy.Ignore);

        await Get(f);
        Assert.Empty(h.Clock.Delays);
        await Get(f, "https://example.org/due");

        Assert.Equal([TimeSpan.FromMilliseconds(h.Options.MinDelayPerHostMs)], h.Clock.Delays);
    }

    [Fact]
    public async Task RateLimit_UsesPerSourceMinDelay()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Page, "a").Text("https://example.org/due", "b");
        var f = h.Create(RobotsPolicy.Ignore, minDelayMs: 500);

        await Get(f);
        await Get(f, "https://example.org/due");

        Assert.Equal([TimeSpan.FromMilliseconds(500)], h.Clock.Delays);
    }

    [Fact]
    public async Task RateLimit_DifferentHosts_DoNotWait()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Page, "a").Text("https://other.example/x", "b");
        var f = h.Create(RobotsPolicy.Ignore);

        await Get(f);
        await Get(f, "https://other.example/x");

        Assert.Empty(h.Clock.Delays);
    }

    [Fact]
    public async Task CrawlDelay_LongerThanBase_SpacesNextRequest()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Robots, "User-agent: *\nCrawl-delay: 5\n").Text(Page, "a").Text("https://example.org/due", "b");
        var f = h.Create();

        await Get(f);
        await Get(f, "https://example.org/due");

        Assert.Equal(TimeSpan.FromSeconds(5), h.Clock.Delays[^1]);
    }

    [Fact]
    public async Task CrawlDelay_IsCapped()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Robots, "User-agent: *\nCrawl-delay: 999\n").Text(Page, "a").Text("https://example.org/due", "b");
        var f = h.Create();

        await Get(f);
        await Get(f, "https://example.org/due");

        Assert.Equal(TimeSpan.FromSeconds(h.Options.CrawlDelayCapSeconds), h.Clock.Delays[^1]);
    }

    [Fact]
    public async Task CrawlDelay_ShorterThanBase_DoesNotLowerTheBaseDelay()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Robots, "User-agent: *\nCrawl-delay: 1\n").Text(Page, "a").Text("https://example.org/due", "b");
        var f = h.Create();

        await Get(f);
        await Get(f, "https://example.org/due");

        Assert.Equal(TimeSpan.FromMilliseconds(h.Options.MinDelayPerHostMs), h.Clock.Delays[^1]);
    }

    // ---- User-Agent ----

    [Fact]
    public async Task UserAgent_Honest_IsCastingRadarWithContact()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Page, "ok");

        await Get(h.Create(RobotsPolicy.Ignore, UserAgentPolicy.Honest));

        var ua = h.Handler.Requests.Single().UserAgent!;
        Assert.StartsWith("CastingRadar/", ua);
        Assert.DoesNotContain("Mozilla", ua);
    }

    [Fact]
    public async Task UserAgent_Browser_IsTheFixedBrowserString_AlsoForRobots()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Robots, "User-agent: *\nDisallow:\n").Text(Page, "ok");

        await Get(h.Create(RobotsPolicy.Respect, UserAgentPolicy.Browser));

        Assert.All(h.Handler.Requests, r => Assert.Equal(h.Options.BrowserUserAgent, r.UserAgent));
        Assert.Equal(2, h.Handler.Requests.Count);
    }

    [Fact]
    public async Task UserAgent_CannotBeOverriddenByFetchOptionsHeaders()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Page, "ok");
        var opts = new FetchOptions { Headers = new Dictionary<string, string> { ["User-Agent"] = "Evil/1.0" } };

        await h.Create(RobotsPolicy.Ignore).GetAsync(new Uri(Page), opts);

        Assert.StartsWith("CastingRadar/", h.Handler.Requests.Single().UserAgent!);
    }

    // ---- redirect ----

    [Fact]
    public async Task Redirect_IsFollowedManually()
    {
        var h = new FetcherHarness();
        h.Handler.Redirect("https://example.org/old", "https://example.org/new", 301).Text("https://example.org/new", "nuovo");

        var res = await Get(h.Create(RobotsPolicy.Ignore), "https://example.org/old");

        Assert.Equal("nuovo", res.Body);
    }

    [Fact]
    public async Task Redirect_Loop_FailsAfterMaxRedirects()
    {
        var h = new FetcherHarness();
        h.Handler.Redirect("https://example.org/a", "https://example.org/b").Redirect("https://example.org/b", "https://example.org/a");

        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Get(h.Create(RobotsPolicy.Ignore), "https://example.org/a"));

        Assert.Contains("redirect", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(h.Options.MaxRedirects + 1, h.Handler.Requests.Count);
    }

    [Fact]
    public async Task Redirect_ToPrivateHost_IsBlockedByConnectGuard()
    {
        var h = new FetcherHarness();
        // L'host pubblico e' scriptato; il salto verso 10.0.0.5 passa dal vero SocketsHttpHandler con la guardia SSRF:
        // la guardia rifiuta l'indirizzo prima di aprire il socket (nessuna rete).
        using var guarded = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            ConnectCallback = PrivateAddressGuard.CreateConnectCallback(h.Options),
        };
        h.Handler.Fallback = new HttpMessageInvoker(guarded);
        h.Handler.Text(Robots, "User-agent: *\nDisallow:\n")
            .Redirect(Page, "http://10.0.0.5/admin", 302);

        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Get(h.Create(RobotsPolicy.Ignore)));

        Assert.Equal(ConnectorFailureKind.Blocked, ex.Kind);
    }

    [Fact]
    public async Task Redirect_ToPrivateHost_WithRespect_IsBlockedAtRobotsFetch()
    {
        var h = new FetcherHarness();
        using var guarded = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            ConnectCallback = PrivateAddressGuard.CreateConnectCallback(h.Options),
        };
        h.Handler.Fallback = new HttpMessageInvoker(guarded);
        h.Handler.Text(Robots, "User-agent: *\nDisallow:\n").Redirect(Page, "http://192.168.1.10/router", 301);

        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Get(h.Create(RobotsPolicy.Respect)));

        Assert.Equal(ConnectorFailureKind.Blocked, ex.Kind); // "destinazione non consentita", non "robots.txt"
        Assert.DoesNotContain("robots.txt", ex.Message);
    }

    [Fact]
    public async Task UnsupportedScheme_IsConfigError()
    {
        var h = new FetcherHarness();

        var ex = await Assert.ThrowsAsync<ConnectorException>(
            () => h.Create(RobotsPolicy.Ignore).GetAsync(new Uri("file:///etc/passwd")));

        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
    }

    // ---- 429/503, Retry-After, retry ----

    [Fact]
    public async Task RetryAfter_WithinMax_IsWaitedThenRetried()
    {
        var h = new FetcherHarness();
        h.Handler.Route(Page, () => ScriptedHandler.WithRetryAfter(429, TimeSpan.FromSeconds(10)), () => ScriptedHandler.Make(200, "ok"));

        var res = await Get(h.Create(RobotsPolicy.Ignore));

        Assert.Equal("ok", res.Body);
        Assert.Contains(TimeSpan.FromSeconds(10), h.Clock.Delays);
        Assert.Equal(2, h.Handler.Requests.Count);
    }

    [Fact]
    public async Task RetryAfter_BeyondMax_IsNotWaited_AndResponseIsReturned()
    {
        var h = new FetcherHarness();
        h.Handler.Route(Page, () => ScriptedHandler.WithRetryAfter(503, TimeSpan.FromSeconds(h.Options.MaxRetryAfterSeconds + 1)));

        var res = await Get(h.Create(RobotsPolicy.Ignore));

        Assert.Equal(503, res.StatusCode);
        Assert.Empty(h.Clock.Delays);
        Assert.Single(h.Handler.Requests);
    }

    [Fact]
    public async Task RetryAfter_IsHonouredOnlyOnce()
    {
        var h = new FetcherHarness();
        h.Handler.Route(Page, () => ScriptedHandler.WithRetryAfter(429, TimeSpan.FromSeconds(5)));

        var res = await Get(h.Create(RobotsPolicy.Ignore));

        Assert.Equal(429, res.StatusCode);
        Assert.Equal(2, h.Handler.Requests.Count);
    }

    [Fact]
    public async Task RetryAfter_HttpDate_IsComputedAgainstTheClock()
    {
        var h = new FetcherHarness();
        var resume = h.Clock.GetUtcNow().AddSeconds(20);
        h.Handler.Route(Page,
            () => { var r = ScriptedHandler.Make(429); r.Headers.RetryAfter = new RetryConditionHeaderValue(resume); return r; },
            () => ScriptedHandler.Make(200, "ok"));

        var res = await Get(h.Create(RobotsPolicy.Ignore));

        Assert.Equal("ok", res.Body);
        Assert.Contains(TimeSpan.FromSeconds(20), h.Clock.Delays);
    }

    [Fact]
    public async Task ServerError_IsRetriedWithBackoff_ThenSucceeds()
    {
        var h = new FetcherHarness();
        h.Handler.Route(Page, () => ScriptedHandler.Make(500), () => ScriptedHandler.Make(502), () => ScriptedHandler.Make(200, "ok"));

        var res = await Get(h.Create(RobotsPolicy.Ignore));

        Assert.Equal("ok", res.Body);
        Assert.Equal(3, h.Handler.Requests.Count);
        Assert.Contains(TimeSpan.FromSeconds(2), h.Clock.Delays);
        Assert.Contains(TimeSpan.FromSeconds(4), h.Clock.Delays);
    }

    [Fact]
    public async Task ServerError_AfterMaxRetries_ReturnsTheErrorResponse()
    {
        var h = new FetcherHarness();
        h.Handler.Route(Page, () => ScriptedHandler.Make(500, "boom"));

        var res = await Get(h.Create(RobotsPolicy.Ignore));

        Assert.Equal(500, res.StatusCode);
        Assert.Equal(h.Options.MaxRetries + 1, h.Handler.Requests.Count);
    }

    [Fact]
    public async Task NotFound_IsNotRetried()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Page, "no", 404);

        var res = await Get(h.Create(RobotsPolicy.Ignore));

        Assert.Equal(404, res.StatusCode);
        Assert.Single(h.Handler.Requests);
    }

    [Fact]
    public async Task OversizedBody_ThrowsParseError()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Page, new string('x', 2000));

        var ex = await Assert.ThrowsAsync<ConnectorException>(() =>
            h.Create(RobotsPolicy.Ignore).GetAsync(new Uri(Page), new FetchOptions { MaxResponseBytes = 100 }));

        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task NotModified_ReturnsNullBody()
    {
        var h = new FetcherHarness();
        h.Handler.Route(Page, () => new HttpResponseMessage(HttpStatusCode.NotModified));

        var res = await h.Create(RobotsPolicy.Ignore).GetAsync(new Uri(Page), new FetchOptions { IfNoneMatch = "\"v1\"" });

        Assert.True(res.IsNotModified);
        Assert.Null(res.Body);
    }

    [Fact]
    public async Task Cancellation_Propagates()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Page, "ok");
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => h.Create(RobotsPolicy.Ignore).GetAsync(new Uri(Page), null, cts.Token));
    }

    [Fact]
    public async Task OpenRead_ReturnsStream_AndFailsOnHttpError()
    {
        var h = new FetcherHarness();
        h.Handler.Text(Page, "contenuto").Text("https://example.org/ko", "no", 404);
        var f = h.Create(RobotsPolicy.Ignore);

        await using (var s = await f.OpenReadAsync(new Uri(Page)))
        using (var reader = new StreamReader(s))
            Assert.Equal("contenuto", await reader.ReadToEndAsync());

        var ex = await Assert.ThrowsAsync<ConnectorException>(() => f.OpenReadAsync(new Uri("https://example.org/ko")));
        Assert.Equal(ConnectorFailureKind.Http, ex.Kind);
    }

    [Fact]
    public async Task DownloadToTempFile_WritesFile_AndEnforcesLimit()
    {
        var h = new FetcherHarness();
        h.Options.TempDirectory = Path.Combine(Path.GetTempPath(), $"polite-{Guid.NewGuid():N}");
        h.Handler.Text(Page, new string('x', 500));
        var f = h.Create(RobotsPolicy.Ignore);
        try
        {
            var path = await f.DownloadToTempFileAsync(new Uri(Page), 10_000);
            Assert.Equal(500, new FileInfo(path).Length);

            await Assert.ThrowsAsync<ConnectorException>(() => f.DownloadToTempFileAsync(new Uri(Page), 100));
            Assert.Single(Directory.GetFiles(h.Options.TempDirectory)); // il file oltre il limite e' stato rimosso
        }
        finally
        {
            if (Directory.Exists(h.Options.TempDirectory)) Directory.Delete(h.Options.TempDirectory, true);
        }
    }

    [Fact]
    public async Task Post_IsNeverRetried()
    {
        var h = new FetcherHarness();
        h.Handler.Route(Page, () => ScriptedHandler.Make(500));
        var req = new HttpRequestMessage(HttpMethod.Post, Page) { Content = new StringContent("{}") };

        var res = await h.Create(RobotsPolicy.Ignore).SendAsync(req);

        Assert.Equal(500, res.StatusCode);
        Assert.Single(h.Handler.Requests);
    }
}
