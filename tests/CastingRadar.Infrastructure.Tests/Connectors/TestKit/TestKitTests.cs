using System.Text;
using CastingRadar.Application.Connectors;

namespace CastingRadar.Infrastructure.Tests.Connectors.TestKit;

/// <summary>Verifica degli helper condivisi (design §9.3): i WP dei connettori si fidano di questi comportamenti.</summary>
public class TestKitTests
{
    [Fact]
    public async Task Fetcher_returns_mapped_response_and_records_request()
    {
        var http = new FixturePoliteFetcher().Map("https://a.example.invalid/x?p=1", FixtureResponse.Text("ciao", 200));
        var r = await http.GetAsync(new Uri("https://a.example.invalid/x?p=1"),
            new FetchOptions { Accept = "application/json", Headers = new Dictionary<string, string> { ["X-Test"] = "1" } });

        Assert.True(r.IsSuccess);
        Assert.Equal("ciao", r.Body);
        var req = Assert.Single(http.Requests);
        Assert.Equal(HttpMethod.Get, req.Method);
        Assert.Equal("application/json", req.RequestHeaders["accept"]);
        Assert.Equal("1", req.RequestHeaders["X-Test"]);
    }

    [Fact]
    public async Task Fetcher_fails_on_unmapped_url()
    {
        var http = new FixturePoliteFetcher().Map("https://a.example.invalid/x", FixtureResponse.Text("ok"));
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => http.GetAsync(new Uri("https://evil.example.invalid/")));
        Assert.Contains("evil.example.invalid", ex.Message);
        // La richiesta fallita e' comunque registrata.
        Assert.Single(http.Requests);
    }

    [Fact]
    public async Task Fetcher_sequence_returns_responses_in_order_and_repeats_last()
    {
        var http = new FixturePoliteFetcher().MapSequence("https://a.example.invalid/p",
            FixtureResponse.Text("uno"), FixtureResponse.Text("due"));
        var u = new Uri("https://a.example.invalid/p");
        Assert.Equal("uno", (await http.GetAsync(u)).Body);
        Assert.Equal("due", (await http.GetAsync(u)).Body);
        Assert.Equal("due", (await http.GetAsync(u)).Body);
    }

    [Fact]
    public async Task Fetcher_predicate_route_and_status_responses()
    {
        var http = new FixturePoliteFetcher().Map(u => u.Query.Contains("page=2"), _ => FixtureResponse.Status(429,
            new Dictionary<string, string> { ["Retry-After"] = "120" }));
        var r = await http.GetAsync(new Uri("https://a.example.invalid/l?page=2"));
        Assert.False(r.IsSuccess);
        Assert.Equal(429, r.StatusCode);
        Assert.Equal("120", r.GetHeader("retry-after"));
    }

    [Fact]
    public async Task Fetcher_not_modified_has_null_body()
    {
        var http = new FixturePoliteFetcher().Map("https://a.example.invalid/n", FixtureResponse.Status(304));
        var r = await http.GetAsync(new Uri("https://a.example.invalid/n"));
        Assert.True(r.IsNotModified);
        Assert.Null(r.Body);
    }

    [Fact]
    public async Task Fetcher_SendAsync_records_method_headers_and_body()
    {
        var http = new FixturePoliteFetcher().MapRequest(
            (u, req) => req?.Method == HttpMethod.Post && u.AbsolutePath == "/search",
            (_, _) => FixtureResponse.Text("{\"ok\":true}"));
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://a.example.invalid/search")
        {
            Content = new StringContent("{\"q\":1}", Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("X-Api", "k");

        var r = await http.SendAsync(request);
        Assert.Equal("{\"ok\":true}", r.Body);
        var rec = Assert.Single(http.Requests);
        Assert.Equal(HttpMethod.Post, rec.Method);
        Assert.Equal("{\"q\":1}", rec.Body);
        Assert.Equal("k", rec.RequestHeaders["X-Api"]);
    }

    [Fact]
    public async Task Fetcher_OpenRead_preserves_raw_bytes_for_non_utf8_content()
    {
        var latin1 = Encoding.Latin1.GetBytes("perché");
        var http = new FixturePoliteFetcher().Map("https://a.example.invalid/f.csv", FixtureResponse.Binary(latin1));
        await using var s = await http.OpenReadAsync(new Uri("https://a.example.invalid/f.csv"));
        using var ms = new MemoryStream();
        await s.CopyToAsync(ms);
        Assert.Equal(latin1, ms.ToArray());
    }

    [Fact]
    public async Task Fetcher_OpenRead_on_error_status_throws_ConnectorException_Http()
    {
        var http = new FixturePoliteFetcher().Map("https://a.example.invalid/f", FixtureResponse.Status(404));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => http.OpenReadAsync(new Uri("https://a.example.invalid/f")));
        Assert.Equal(ConnectorFailureKind.Http, ex.Kind);
    }

    [Fact]
    public async Task Fetcher_DownloadToTempFile_writes_file_and_enforces_cap()
    {
        var http = new FixturePoliteFetcher().Map("https://a.example.invalid/z", FixtureResponse.Binary(new byte[1000]));
        var path = await http.DownloadToTempFileAsync(new Uri("https://a.example.invalid/z"), 5000);
        try { Assert.Equal(1000, new FileInfo(path).Length); }
        finally { File.Delete(path); }

        await Assert.ThrowsAsync<ConnectorException>(() =>
            http.DownloadToTempFileAsync(new Uri("https://a.example.invalid/z"), 999));
    }

    [Fact]
    public void FixedTimeProvider_is_fixed_and_advanceable()
    {
        var clock = new FixedTimeProvider();
        Assert.Equal(FixedTimeProvider.DefaultNow, clock.GetUtcNow());
        Assert.Equal(clock.GetUtcNow(), clock.GetUtcNow());
        clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(FixedTimeProvider.DefaultNow.AddDays(1), clock.GetUtcNow());
    }

    [Fact]
    public async Task InMemoryLeadSink_is_idempotent_by_LeadKey_and_rejects_natural_persons()
    {
        var sink = new InMemoryLeadSink();
        var prov = new LeadProvenance(1, "S", null, FixedTimeProvider.DefaultNow.UtcDateTime,
            CastingRadar.Domain.Enums.Reliability.DaVerificare, null, null);
        LeadSubmission Sub(string name, string? cf) =>
            new(new LeadCandidate(name, cf, "Roma", null, null, null), prov);

        var first = await sink.UpsertManyAsync([Sub("Teatro A", "01234567890"), Sub("Persona", "RSSMRA80A01H501U"), Sub("Senza CF", null)]);
        Assert.Equal([LeadOutcome.Created, LeadOutcome.Skipped, LeadOutcome.Created], first.Select(r => r.Outcome));

        var second = await sink.UpsertManyAsync([Sub("Altro Nome", "01234567890"), Sub("SENZA cf", null)]);
        Assert.Equal([LeadOutcome.Merged, LeadOutcome.Merged], second.Select(r => r.Outcome));
        Assert.Equal(5, sink.Submissions.Count);
        Assert.Equal(2, sink.ByKey.Count);
    }

    [Fact]
    public void FixtureFiles_reads_testdata_copied_to_output()
    {
        var html = FixtureFiles.ReadText("ticonsiglio_listing.html");
        Assert.False(string.IsNullOrWhiteSpace(html));
    }
}
