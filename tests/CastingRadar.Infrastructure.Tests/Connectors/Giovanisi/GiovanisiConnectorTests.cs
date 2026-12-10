using System.Runtime.CompilerServices;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.Giovanisi;
using Microsoft.Extensions.Logging.Abstractions;

namespace CastingRadar.Infrastructure.Tests.Connectors.Giovanisi;

public class GiovanisiConnectorTests
{
    private static readonly string Dir = Path.Combine(
        Path.GetDirectoryName(SourcePath())!, "TestData");

    private static string SourcePath([CallerFilePath] string p = "") => p;
    private static string Fixture(string name) => File.ReadAllText(Path.Combine(Dir, name));

    private sealed class FakeFetcher(Func<Uri, FetchResponse> handler) : IPoliteFetcher
    {
        public List<Uri> Requests { get; } = [];

        public Task<FetchResponse> GetAsync(Uri url, FetchOptions? options = null, CancellationToken ct = default)
        {
            Requests.Add(url);
            return Task.FromResult(handler(url));
        }

        public Task<FetchResponse> SendAsync(HttpRequestMessage request, FetchOptions? options = null, CancellationToken ct = default) =>
            throw new NotSupportedException();
        public Task<Stream> OpenReadAsync(Uri url, FetchOptions? options = null, CancellationToken ct = default) =>
            throw new NotSupportedException();
        public Task<string> DownloadToTempFileAsync(Uri url, long maxBytes, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private static FetchResponse Json(string body, int total = 7, int totalPages = 2, int status = 200) =>
        new(status, body, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["X-WP-Total"] = total.ToString(),
            ["X-WP-TotalPages"] = totalPages.ToString(),
        });

    private static int PageOf(Uri u) =>
        int.Parse(System.Web.HttpUtility.ParseQueryString(u.Query)["page"]!);

    private static ConnectorContext Ctx(IPoliteFetcher http, string? options = null)
    {
        var seed = new GiovanisiConnector().Seeds[0];
        var info = new DataSourceInfo(1, seed.Name, seed.Kind, GiovanisiConnector.Type, seed.BaseUrl,
            seed.Region, seed.Regione, seed.Category, seed.Priority, seed.IsOfficial,
            options ?? seed.OptionsJson, seed.LicenseName, seed.LicenseUrl,
            seed.RobotsPolicy, seed.UserAgentPolicy, seed.MinDelayMs);
        return new ConnectorContext(info, http, TimeProvider.System, null, null, RunTrigger.Schedule,
            NullLogger.Instance);
    }

    private static async Task<List<ConnectorItem>> RunAsync(GiovanisiConnector c, ConnectorContext ctx)
    {
        var list = new List<ConnectorItem>();
        await foreach (var i in c.FetchAsync(ctx, CancellationToken.None)) list.Add(i);
        return list;
    }

    private static FakeFetcher TwoPages() => new(u => PageOf(u) switch
    {
        1 => Json(Fixture("giovanisi_page1.json")),
        2 => Json(Fixture("giovanisi_page2.json")),
        _ => Json("""{"code":"rest_post_invalid_page_number"}""", status: 400),
    });

    [Fact]
    public async Task Nominal_two_pages_stops_at_total_pages_and_maps_fields()
    {
        var http = TwoPages();
        var items = (await RunAsync(new GiovanisiConnector(), Ctx(http))).Cast<BandoCandidate>().ToList();

        Assert.Equal(7, items.Count);
        Assert.Equal(2, http.Requests.Count); // niente richiesta oltre X-WP-TotalPages
        Assert.Contains("per_page=100", http.Requests[0].Query);
        Assert.Contains("_fields=id,date,link,title", http.Requests[0].Query);

        var first = items[0];
        Assert.Equal("119674", first.ExternalId);
        Assert.Equal("Impresa digitale 2026: Servizi Innovativi Strategici", first.Title);
        Assert.Equal("https://giovanisi.it/bando/impresa-digitale-2026-servizi-innovativi-strategici/", first.SourceUrl);
        // 2026-12-03T14:02:49 Europe/Rome (CET, UTC+1) = 13:02:49 UTC
        Assert.Equal(new DateTime(2026, 12, 3, 13, 2, 49, DateTimeKind.Utc), first.PublishedAt);
        Assert.Null(first.Deadline);
        Assert.Null(first.Destinatario);
        Assert.Null(first.IssuerName);
        Assert.Null(first.ApplicationUrl);
    }

    [Fact]
    public async Task Html_entities_in_title_are_decoded()
    {
        var items = (await RunAsync(new GiovanisiConnector(), Ctx(TwoPages()))).Cast<BandoCandidate>().ToList();
        var apicoltura = items.Single(i => i.ExternalId == "107799");
        Assert.Equal("Investimenti per il settore dell’apicoltura 2025", apicoltura.Title);
        // estate: CEST (UTC+2)
        Assert.Equal(new DateTime(2025, 7, 21, 12, 52, 54, DateTimeKind.Utc), apicoltura.PublishedAt);
    }

    [Fact]
    public async Task Without_total_pages_header_stops_on_empty_page()
    {
        var http = new FakeFetcher(u => PageOf(u) switch
        {
            1 => new FetchResponse(200, Fixture("giovanisi_page1.json"), new Dictionary<string, string>()),
            _ => new FetchResponse(200, "[]", new Dictionary<string, string>()),
        });
        var items = await RunAsync(new GiovanisiConnector(), Ctx(http));
        Assert.Equal(4, items.Count);
        Assert.Equal(2, http.Requests.Count);
    }

    [Fact]
    public async Task Bad_request_beyond_last_page_is_end_not_error()
    {
        var http = new FakeFetcher(u => PageOf(u) switch
        {
            1 => new FetchResponse(200, Fixture("giovanisi_page1.json"), new Dictionary<string, string>()),
            _ => new FetchResponse(400, """{"code":"rest_post_invalid_page_number"}""", new Dictionary<string, string>()),
        });
        var items = await RunAsync(new GiovanisiConnector(), Ctx(http));
        Assert.Equal(4, items.Count);
    }

    [Fact]
    public async Task Empty_first_page_yields_nothing()
    {
        var http = new FakeFetcher(_ => Json("[]", 0, 0));
        Assert.Empty(await RunAsync(new GiovanisiConnector(), Ctx(http)));
    }

    [Fact]
    public async Task MaxPages_caps_pagination()
    {
        var http = TwoPages();
        var items = await RunAsync(new GiovanisiConnector(), Ctx(http, """{"maxPages":1}"""));
        Assert.Equal(4, items.Count);
        Assert.Single(http.Requests);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"id":1}""")]
    [InlineData("")]
    public async Task Malformed_body_is_Parse_exception(string body)
    {
        var http = new FakeFetcher(_ => Json(body));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => RunAsync(new GiovanisiConnector(), Ctx(http)));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task Items_missing_fields_are_skipped_or_null_never_invented()
    {
        const string body = """
            [{"id":1,"link":"https://giovanisi.it/bando/a/","title":{"rendered":"A"}},
             {"id":2,"date":"2026-01-01T10:00:00","title":{"rendered":"senza link"}},
             {"id":3,"date":"2026-01-01T10:00:00","link":"https://giovanisi.it/bando/c/"},
             {"date":"2026-01-01T10:00:00","link":"https://giovanisi.it/bando/d/","title":{"rendered":"D"}}]
            """;
        var http = new FakeFetcher(_ => Json(body, 4, 1));
        var items = (await RunAsync(new GiovanisiConnector(), Ctx(http))).Cast<BandoCandidate>().ToList();
        Assert.Equal(2, items.Count);
        Assert.Equal("1", items[0].ExternalId);
        Assert.Null(items[0].PublishedAt);
        Assert.Null(items[1].ExternalId);
        Assert.NotNull(items[1].PublishedAt);
    }

    [Fact]
    public async Task Duplicate_ids_across_pages_are_emitted_once()
    {
        const string body = """[{"id":1,"date":"2026-01-01T10:00:00","link":"https://giovanisi.it/bando/a/","title":{"rendered":"A"}}]""";
        var http = new FakeFetcher(_ => Json(body, 2, 2));
        var items = await RunAsync(new GiovanisiConnector(), Ctx(http));
        Assert.Single(items);
    }

    [Theory]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(503)]
    public async Task Http_errors_map_to_Http_failure(int status)
    {
        var http = new FakeFetcher(_ => new FetchResponse(status, "x", new Dictionary<string, string>()));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => RunAsync(new GiovanisiConnector(), Ctx(http)));
        Assert.Equal(ConnectorFailureKind.Http, ex.Kind);
        Assert.Equal($"HTTP {status}", ex.Message);
    }

    [Fact]
    public async Task Error_on_second_page_after_items_propagates_after_first_page_items()
    {
        var http = new FakeFetcher(u => PageOf(u) == 1
            ? Json(Fixture("giovanisi_page1.json"))
            : new FetchResponse(503, null, new Dictionary<string, string>()));
        var got = new List<ConnectorItem>();
        var ex = await Assert.ThrowsAsync<ConnectorException>(async () =>
        {
            await foreach (var i in new GiovanisiConnector().FetchAsync(Ctx(http), CancellationToken.None)) got.Add(i);
        });
        Assert.Equal(4, got.Count);
        Assert.Equal(ConnectorFailureKind.Http, ex.Kind);
    }

    [Fact]
    public void ValidateOptions_rejects_bad_values_and_unknown_members()
    {
        var c = new GiovanisiConnector();
        c.ValidateOptions(null);
        c.ValidateOptions("""{"perPage":50}""");
        foreach (var bad in new[] { """{"perPage":0}""", """{"perPage":101}""", """{"maxPages":0}""",
                     """{"endpointUrl":"ftp://x"}""", """{"perPag":10}""" })
        {
            var ex = Assert.Throws<ConnectorException>(() => c.ValidateOptions(bad));
            Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
        }
    }

    [Fact]
    public void Seed_is_complete()
    {
        var c = new GiovanisiConnector();
        Assert.Equal("giovanisi-wp", c.ConnectorType);
        Assert.Equal(DataSourceKind.Bando, c.Kind);
        Assert.Equal(ConnectorOutputs.Bando, c.Outputs);
        var s = Assert.Single(c.Seeds);
        Assert.Equal(DataSourceKind.Bando, s.Kind);
        Assert.False(string.IsNullOrWhiteSpace(s.Name));
        Assert.False(string.IsNullOrWhiteSpace(s.LicenseName));
        Assert.False(string.IsNullOrWhiteSpace(s.LicenseNotes));
        Assert.Equal(RobotsPolicy.Respect, s.RobotsPolicy);
        Assert.Equal(UserAgentPolicy.Honest, s.UserAgentPolicy);
        Assert.Equal(ScheduleMode.Interval, s.ScheduleMode);
        Assert.Equal(1440, s.IntervalMinutes);
        Assert.Contains("2026-12-09", s.Notes);
        Assert.Contains("robots", s.Notes, StringComparison.OrdinalIgnoreCase);
        c.ValidateOptions(s.OptionsJson);

        var entity = s.ToEntity(c.ConnectorType, new DateTime(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal("giovanisi-wp", entity.ConnectorType);
    }
}
