using System.Text;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.EuSedia;
using Microsoft.Extensions.Logging.Abstractions;

namespace CastingRadar.Infrastructure.Tests.Connectors.EuSedia;

public class EuSediaConnectorTests
{
    private const string ExpectedQuery =
        """{"bool":{"must":[{"terms":{"type":["1","2","8"]}},{"terms":{"status":["31094501","31094502"]}},{"terms":{"frameworkProgramme":["43251814"]}}]}}""";

    private static readonly DateTime Now = new(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);

    // ---- fakes ----

    private sealed record Captured(HttpMethod Method, Uri Uri, string Boundary, Dictionary<string, (string Value, string? ContentType)> Parts);

    private sealed class FakePoliteFetcher(Func<int, FetchResponse> respond) : IPoliteFetcher
    {
        public List<Captured> Requests { get; } = [];

        public async Task<FetchResponse> SendAsync(HttpRequestMessage request, FetchOptions? options = null, CancellationToken ct = default)
        {
            var multipart = Assert.IsType<MultipartFormDataContent>(request.Content);
            var parts = new Dictionary<string, (string, string?)>();
            foreach (var part in multipart)
            {
                var name = part.Headers.ContentDisposition!.Name!.Trim('"');
                parts[name] = (await part.ReadAsStringAsync(ct), part.Headers.ContentType?.MediaType);
            }
            var boundary = multipart.Headers.ContentType!.Parameters.First(p => p.Name == "boundary").Value!;
            Requests.Add(new(request.Method, request.RequestUri!, boundary, parts));
            return respond(Requests.Count);
        }

        public Task<FetchResponse> GetAsync(Uri url, FetchOptions? options = null, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Stream> OpenReadAsync(Uri url, FetchOptions? options = null, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<string> DownloadToTempFileAsync(Uri url, long maxBytes, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FixedClock(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utc, TimeSpan.Zero);
    }

    private static FetchResponse Ok(string body) => new(200, body, new Dictionary<string, string>());

    private static string Fixture(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var p = Path.Combine(dir.FullName, "TestData", "Connectors", "eu-sedia", name);
            if (File.Exists(p)) return File.ReadAllText(p, Encoding.UTF8);
            var alt = Path.Combine(dir.FullName, "tests", "CastingRadar.Infrastructure.Tests", "TestData", "Connectors", "eu-sedia", name);
            if (File.Exists(alt)) return File.ReadAllText(alt, Encoding.UTF8);
            dir = dir.Parent;
        }
        throw new FileNotFoundException($"Fixture non trovata: {name}");
    }

    private static FetchResponse ThreePages(int n) => Ok(Fixture(n switch { 1 => "page1.json", 2 => "page2.json", _ => "page3-empty.json" }));

    private static ConnectorContext Ctx(IPoliteFetcher http, string? optionsJson = """{"pageSize":3}""") => new(
        new DataSourceInfo(1, "EU Funding & Tenders (SEDIA)", DataSourceKind.Bando, EuSediaConnector.Type,
            EuSediaConnector.DefaultEndpoint, SourceRegion.Europe, null, null, 100, true, optionsJson, null, null,
            RobotsPolicy.Respect, UserAgentPolicy.Honest, null),
        http, new FixedClock(Now), null, null, RunTrigger.Manual, NullLogger.Instance);

    private static async Task<List<BandoCandidate>> Run(EuSediaConnector c, ConnectorContext ctx)
    {
        var items = new List<BandoCandidate>();
        await foreach (var i in c.FetchAsync(ctx, CancellationToken.None)) items.Add(Assert.IsType<BandoCandidate>(i));
        return items;
    }

    // ---- tests ----

    [Fact]
    public async Task Request_is_post_with_exact_multipart_body_and_query_string()
    {
        var http = new FakePoliteFetcher(ThreePages);
        await Run(new EuSediaConnector(), Ctx(http, optionsJson: null));

        var first = http.Requests[0];
        Assert.Equal(HttpMethod.Post, first.Method);
        Assert.Equal(
            "https://api.tech.ec.europa.eu/search-api/prod/rest/search?apiKey=SEDIA&text=***&pageSize=50&pageNumber=1",
            first.Uri.ToString());
        Assert.Equal(["languages", "query"], first.Parts.Keys.OrderBy(k => k).ToArray());
        Assert.Equal(ExpectedQuery, first.Parts["query"].Value);
        Assert.Equal("application/json", first.Parts["query"].ContentType);
        Assert.Equal("""["en"]""", first.Parts["languages"].Value);
        Assert.Equal("application/json", first.Parts["languages"].ContentType);
    }

    [Fact]
    public async Task Paginates_with_pageNumber_until_empty_page()
    {
        var http = new FakePoliteFetcher(ThreePages);
        var items = await Run(new EuSediaConnector(), Ctx(http));

        Assert.Equal(3, http.Requests.Count);
        Assert.Equal([1, 2, 3], http.Requests.Select(r => int.Parse(System.Web.HttpUtility.ParseQueryString(r.Uri.Query)["pageNumber"]!)));
        Assert.All(http.Requests, r => Assert.Equal("3", System.Web.HttpUtility.ParseQueryString(r.Uri.Query)["pageSize"]));
        Assert.Equal(6, items.Count);
        Assert.Equal(6, items.Select(i => i.ExternalId).Distinct().Count());
    }

    [Fact]
    public async Task MaxPages_limits_pages_read()
    {
        var http = new FakePoliteFetcher(ThreePages);
        var items = await Run(new EuSediaConnector(), Ctx(http, """{"pageSize":3,"maxPages":1}"""));

        Assert.Single(http.Requests);
        Assert.Equal(3, items.Count);
    }

    [Fact]
    public async Task Maps_call_to_BandoCandidate_with_link_to_call_page()
    {
        var http = new FakePoliteFetcher(ThreePages);
        var items = await Run(new EuSediaConnector(), Ctx(http));

        var call = items[0];
        Assert.Equal("CREA-CULT-2025-COOP-UA-1", call.ExternalId);
        Assert.Equal("Supporting Ukrainian artists and cultural organisations to co-create/showcase", call.Title);
        Assert.Equal(
            "https://ec.europa.eu/info/funding-tenders/opportunities/portal/screen/opportunities/competitive-calls-cs/47365856",
            call.SourceUrl);
        // Cinque cut-off: la prossima dopo il 2026-12-09 e' il 2026-12-14.
        Assert.Equal(new DateTime(2026, 12, 14, 23, 0, 0, DateTimeKind.Utc), call.Deadline);
        Assert.Equal(new DateTime(2026, 6, 15, 11, 23, 1, 345, DateTimeKind.Utc), call.PublishedAt);
        Assert.Equal(Destinatario.Compagnia, call.Destinatario);
        Assert.Contains("Budget: 950000 EUR", call.BodyText);
        Assert.DoesNotContain("<p>", call.BodyText);

        var topic = items[2];
        Assert.Equal("CREA-MEDIA-2027-TVONLINE-3", topic.ExternalId);
        Assert.Contains("/topic-details/CREA-MEDIA-2027-TVONLINE-3", topic.SourceUrl);
        Assert.Equal(new DateTime(2027, 2, 10, 0, 0, 0, DateTimeKind.Utc), topic.Deadline);
    }

    [Fact]
    public async Task DefaultDestinatario_option_overrides_default()
    {
        var http = new FakePoliteFetcher(ThreePages);
        var items = await Run(new EuSediaConnector(), Ctx(http, """{"pageSize":3,"defaultDestinatario":"Ente"}"""));

        Assert.All(items, i => Assert.Equal(Destinatario.Ente, i.Destinatario));
    }

    [Fact]
    public async Task Http_error_becomes_ConnectorException_Http()
    {
        var http = new FakePoliteFetcher(_ => new FetchResponse(500, "boom", new Dictionary<string, string>()));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(new EuSediaConnector(), Ctx(http)));
        Assert.Equal(ConnectorFailureKind.Http, ex.Kind);
        Assert.Contains("500", ex.Message);
    }

    [Fact]
    public async Task Schema_drift_results_without_title_or_url_is_parse_error()
    {
        var http = new FakePoliteFetcher(_ => Ok("""{"totalResults":1,"results":[{"reference":"x","metadata":{}}]}"""));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(new EuSediaConnector(), Ctx(http)));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task Invalid_json_is_parse_error()
    {
        var http = new FakePoliteFetcher(_ => Ok("<html>"));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(new EuSediaConnector(), Ctx(http)));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Theory]
    [InlineData("""{"pageSize":0}""")]
    [InlineData("""{"pageSiz":10}""")]
    [InlineData("""{"statuses":[]}""")]
    public void ValidateOptions_rejects_bad_config(string json)
    {
        var ex = Assert.Throws<ConnectorException>(() => new EuSediaConnector().ValidateOptions(json));
        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
    }

    [Fact]
    public void Contract_and_seed()
    {
        var c = new EuSediaConnector();
        Assert.Equal("eu-sedia", c.ConnectorType);
        Assert.Equal(DataSourceKind.Bando, c.Kind);
        c.ValidateOptions(null);
        var seed = Assert.Single(c.Seeds);
        Assert.Equal(1440, seed.IntervalMinutes);
        Assert.Equal(UserAgentPolicy.Honest, seed.UserAgentPolicy);
        Assert.Equal(RobotsPolicy.Respect, seed.RobotsPolicy);
        Assert.Equal(SourceRegion.Europe, seed.Region);
    }
}
