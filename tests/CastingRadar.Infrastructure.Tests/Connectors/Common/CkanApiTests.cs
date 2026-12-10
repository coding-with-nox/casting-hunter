using CastingRadar.Application.Connectors;
using CastingRadar.Infrastructure.Connectors.Common;
using CastingRadar.Infrastructure.Tests.Connectors.TestKit;

namespace CastingRadar.Infrastructure.Tests.Connectors.Common;

public class CkanApiTests
{
    private static readonly Uri Base = new("https://ckan.example.invalid/api/3/action");

    private const string StazioniPackage = """
    {
      "help": "https://ckan.example.invalid/api/3/action/help_show?name=package_show",
      "success": true,
      "result": {
        "id": "abc-123",
        "name": "stazioni-appaltanti",
        "title": "Stazioni appaltanti",
        "resources": [
          { "id": "r1", "name": "Documentazione", "format": "PDF", "url": "https://files.example.invalid/doc.pdf" },
          { "id": "r2", "name": "Stazioni appaltanti 2025", "format": "csv", "url": "https://files.example.invalid/stazioni-2025.csv" },
          { "id": "r3", "name": "Stazioni appaltanti 2024", "format": "CSV", "url": "https://files.example.invalid/stazioni-2024.csv" },
          { "id": "r4", "name": "Metadati", "format": "JSON", "url": "https://files.example.invalid/meta.json" }
        ]
      }
    }
    """;

    private static string PackageShowUrl(string id) => $"{Base}/package_show?id={Uri.EscapeDataString(id)}";

    [Fact]
    public async Task PackageShow_parses_package_and_resources()
    {
        var http = new FixturePoliteFetcher().Map(PackageShowUrl("stazioni-appaltanti"), FixtureResponse.Text(StazioniPackage));
        var pkg = await new CkanApi(http).PackageShowAsync(Base, "stazioni-appaltanti");

        Assert.Equal("abc-123", pkg.Id);
        Assert.Equal("stazioni-appaltanti", pkg.Name);
        Assert.Equal("Stazioni appaltanti", pkg.Title);
        Assert.Equal(4, pkg.Resources.Count);
        Assert.Equal(new CkanResource("r2", "Stazioni appaltanti 2025", "csv", "https://files.example.invalid/stazioni-2025.csv"), pkg.Resources[1]);
    }

    [Fact]
    public async Task PackageShow_requests_json_and_only_through_the_polite_fetcher()
    {
        var http = new FixturePoliteFetcher().Map(PackageShowUrl("x"), FixtureResponse.Text(StazioniPackage));
        await new CkanApi(http).PackageShowAsync(Base, "x");
        var req = Assert.Single(http.Requests);
        Assert.Equal("application/json", req.Accept);
        Assert.Equal(HttpMethod.Get, req.Method);
    }

    [Fact]
    public async Task ApiBase_trailing_slash_is_normalized_and_id_is_escaped()
    {
        var http = new FixturePoliteFetcher().Map(PackageShowUrl("a b&c"), FixtureResponse.Text(StazioniPackage));
        await new CkanApi(http).PackageShowAsync(new Uri(Base + "/"), "a b&c");
        Assert.Equal($"{Base}/package_show?id=a%20b%26c", http.Requests.Single().Url.AbsoluteUri);
    }

    [Fact]
    public async Task PackageShow_missing_optional_fields_become_null_or_empty()
    {
        const string json = """{"success": true, "result": {"id": "i", "name": "n"}}""";
        var http = new FixturePoliteFetcher().Map(PackageShowUrl("n"), FixtureResponse.Text(json));
        var pkg = await new CkanApi(http).PackageShowAsync(Base, "n");
        Assert.Null(pkg.Title);
        Assert.Empty(pkg.Resources);
    }

    [Fact]
    public async Task PackageShow_resource_fields_of_wrong_type_become_null()
    {
        const string json = """{"success": true, "result": {"id":"i","name":"n","resources":[{"id":5,"url":null,"format":"CSV"}]}}""";
        var http = new FixturePoliteFetcher().Map(PackageShowUrl("n"), FixtureResponse.Text(json));
        var r = (await new CkanApi(http).PackageShowAsync(Base, "n")).Resources.Single();
        Assert.Null(r.Id);
        Assert.Null(r.Url);
        Assert.Equal("CSV", r.Format);
    }

    [Fact]
    public async Task ResolveResourceUrl_picks_first_csv_case_insensitive()
    {
        var http = new FixturePoliteFetcher().Map(PackageShowUrl("d"), FixtureResponse.Text(StazioniPackage));
        var url = await new CkanApi(http).ResolveResourceUrlAsync(Base, "d");
        Assert.Equal("https://files.example.invalid/stazioni-2025.csv", url!.ToString());
    }

    [Fact]
    public async Task ResolveResourceUrl_filters_by_name_contains_ignoring_case()
    {
        var http = new FixturePoliteFetcher().Map(PackageShowUrl("d"), FixtureResponse.Text(StazioniPackage));
        var url = await new CkanApi(http).ResolveResourceUrlAsync(Base, "d", nameContains: "2024");
        Assert.Equal("https://files.example.invalid/stazioni-2024.csv", url!.ToString());

        var url2 = await new CkanApi(http).ResolveResourceUrlAsync(Base, "d", nameContains: "STAZIONI APPALTANTI 2024");
        Assert.NotNull(url2);
    }

    [Fact]
    public async Task ResolveResourceUrl_other_format()
    {
        var http = new FixturePoliteFetcher().Map(PackageShowUrl("d"), FixtureResponse.Text(StazioniPackage));
        var url = await new CkanApi(http).ResolveResourceUrlAsync(Base, "d", format: "json");
        Assert.Equal("https://files.example.invalid/meta.json", url!.ToString());
    }

    [Fact]
    public async Task ResolveResourceUrl_returns_null_when_nothing_matches()
    {
        var http = new FixturePoliteFetcher().Map(PackageShowUrl("d"), FixtureResponse.Text(StazioniPackage));
        var api = new CkanApi(http);
        Assert.Null(await api.ResolveResourceUrlAsync(Base, "d", format: "XLSX"));
        Assert.Null(await api.ResolveResourceUrlAsync(Base, "d", nameContains: "inesistente"));
    }

    [Fact]
    public async Task ResolveResourceUrl_skips_non_http_and_relative_urls()
    {
        const string json = """
        {"success": true, "result": {"id":"i","name":"n","resources":[
          {"name":"a","format":"CSV","url":"ftp://files.example.invalid/a.csv"},
          {"name":"b","format":"CSV","url":"/relative/b.csv"},
          {"name":"c","format":"CSV","url":"file:///etc/passwd"},
          {"name":"d","format":"CSV","url":null},
          {"name":"e","format":"CSV","url":"https://files.example.invalid/e.csv"}]}}
        """;
        var http = new FixturePoliteFetcher().Map(PackageShowUrl("n"), FixtureResponse.Text(json));
        var url = await new CkanApi(http).ResolveResourceUrlAsync(Base, "n");
        Assert.Equal("https://files.example.invalid/e.csv", url!.ToString());
    }

    [Theory]
    [InlineData(404)]
    [InlineData(403)]
    [InlineData(500)]
    public async Task Http_error_is_ConnectorException_Http(int status)
    {
        var http = new FixturePoliteFetcher().Map(PackageShowUrl("d"), FixtureResponse.Status(status));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => new CkanApi(http).PackageShowAsync(Base, "d"));
        Assert.Equal(ConnectorFailureKind.Http, ex.Kind);
        Assert.Contains(status.ToString(), ex.Message);
    }

    [Theory]
    [InlineData("""{"success": false, "error": {"message": "Not found"}}""")]
    [InlineData("""{"result": {"id":"i","name":"n"}}""")]
    [InlineData("""{"success": true}""")]
    [InlineData("""[1,2,3]""")]
    [InlineData("""{"success": "true", "result": {}}""")]
    public async Task Unexpected_ckan_envelope_is_Parse_error(string body)
    {
        var http = new FixturePoliteFetcher().Map(PackageShowUrl("d"), FixtureResponse.Text(body));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => new CkanApi(http).PackageShowAsync(Base, "d"));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Theory]
    [InlineData("<html>Pagina di errore</html>")]
    [InlineData("")]
    [InlineData("{\"success\": tru")]
    public async Task Malformed_json_is_Parse_error_not_crash(string body)
    {
        var http = new FixturePoliteFetcher().Map(PackageShowUrl("d"), FixtureResponse.Text(body));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => new CkanApi(http).PackageShowAsync(Base, "d"));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task PackageShow_result_not_an_object_is_Parse_error()
    {
        var http = new FixturePoliteFetcher().Map(PackageShowUrl("d"), FixtureResponse.Text("""{"success": true, "result": "boh"}"""));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => new CkanApi(http).PackageShowAsync(Base, "d"));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task PackageList_returns_strings_only()
    {
        var http = new FixturePoliteFetcher().Map($"{Base}/package_list",
            FixtureResponse.Text("""{"success": true, "result": ["uno", "due", 3, null, "quattro"]}"""));
        Assert.Equal(["uno", "due", "quattro"], await new CkanApi(http).PackageListAsync(Base));
    }

    [Fact]
    public async Task PackageList_result_not_array_is_Parse_error()
    {
        var http = new FixturePoliteFetcher().Map($"{Base}/package_list", FixtureResponse.Text("""{"success": true, "result": {}}"""));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => new CkanApi(http).PackageListAsync(Base));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task PackageSearch_parses_count_results_and_builds_query()
    {
        const string json = """
        {"success": true, "result": {"count": 42, "results": [
          {"id":"1","name":"a","title":"A","resources":[{"format":"CSV","url":"https://x.example.invalid/a.csv"}]},
          {"id":"2","name":"b"}]}}
        """;
        var http = new FixturePoliteFetcher().Map(u => u.AbsolutePath.EndsWith("/package_search"), _ => FixtureResponse.Text(json));
        var res = await new CkanApi(http).PackageSearchAsync(Base, "teatro & danza", rows: 5, start: 10);

        Assert.Equal(42, res.Count);
        Assert.Equal(2, res.Results.Count);
        Assert.Single(res.Results[0].Resources);
        Assert.Equal($"{Base}/package_search?q=teatro%20%26%20danza&rows=5&start=10", http.Requests.Single().Url.AbsoluteUri);
    }

    [Fact]
    public async Task PackageSearch_without_results_is_empty()
    {
        var http = new FixturePoliteFetcher().Map(u => true, _ => FixtureResponse.Text("""{"success": true, "result": {}}"""));
        var res = await new CkanApi(http).PackageSearchAsync(Base, "x");
        Assert.Equal(0, res.Count);
        Assert.Empty(res.Results);
    }

    [Fact]
    public async Task Unexpected_url_fails_loudly_in_the_fake_fetcher()
    {
        var http = new FixturePoliteFetcher();
        await Assert.ThrowsAsync<InvalidOperationException>(() => new CkanApi(http).PackageShowAsync(Base, "nonmappato"));
    }
}
