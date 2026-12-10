using System.Text.Json;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.Ted;
using CastingRadar.Infrastructure.Tests.Connectors.TestKit;

namespace CastingRadar.Infrastructure.Tests.Connectors.Ted;

/// <summary>
/// WP5. Fixture: risposte reali di api.ted.europa.eu/v3/notices/search catturate il 2026-12-09 (limit 3, link
/// troncati a ITA/ENG); il totale (121) e' quello reale, i test limitano le pagine con maxPages.
/// </summary>
public class TedConnectorTests
{
    private const string Endpoint = "https://api.ted.europa.eu/v3/notices/search";
    private static readonly TedConnector C = new();

    private static string Options(string extra = "") =>
        """{"pageSize":3,"maxPages":2,"defaultDestinatario":"Compagnia","emitLeads":true""" + extra + "}";

    private static FixturePoliteFetcher Fetcher() => new FixturePoliteFetcher().MapRequest(
        (u, r) => r?.Method == HttpMethod.Post && u.AbsoluteUri == Endpoint,
        (_, r) =>
        {
            var page = JsonDocument.Parse(r!.Content!.ReadAsStringAsync().Result).RootElement.GetProperty("page").GetInt32();
            return FixtureResponse.File(page switch { 1 => "Connectors/ted-v3/page1.json", 2 => "Connectors/ted-v3/page2.json", _ => "Connectors/ted-v3/page-empty.json" });
        });

    private static async Task<List<ConnectorItem>> Run(IPoliteFetcher http, string? options = null, DateTime? since = null)
    {
        var ctx = ConnectorTestContext.Create(http, C.Seeds[0], TedConnector.Type, sinceUtc: since, optionsJson: options ?? Options());
        return await ConnectorTestContext.ToListAsync(C.FetchAsync(ctx, CancellationToken.None));
    }

    private static JsonElement Body(RecordedRequest r) => JsonDocument.Parse(r.Body!).RootElement;

    // ---- richiesta ----

    [Fact]
    public async Task First_run_posts_expert_query_with_cpv_place_and_90_day_window()
    {
        var http = Fetcher();
        await Run(http);

        var req = http.Requests[0];
        Assert.Equal(HttpMethod.Post, req.Method);
        Assert.Equal(Endpoint, req.Url.AbsoluteUri);
        Assert.Equal("application/json", req.Accept);
        var body = Body(req);
        Assert.Equal(
            "classification-cpv IN (92312000 923* 79952000) AND place-of-performance IN (IT*) AND publication-date>=20260910",
            body.GetProperty("query").GetString());
        Assert.Equal(3, body.GetProperty("limit").GetInt32());
        Assert.Equal(1, body.GetProperty("page").GetInt32());
        var fields = body.GetProperty("fields").EnumerateArray().Select(f => f.GetString()).ToList();
        Assert.Contains("publication-number", fields);
        Assert.Contains("organisation-identifier-buyer", fields);
        Assert.Contains("classification-cpv", fields);
    }

    [Fact]
    public async Task Incremental_run_uses_since_minus_overlap_and_custom_cpv_and_place()
    {
        var http = Fetcher();
        await Run(http, Options(""","cpv":["92312000"],"placeOfPerformance":["ITI1","ITA"],"overlapDays":2"""),
            since: new DateTime(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc));

        Assert.Equal(
            "classification-cpv IN (92312000) AND place-of-performance IN (ITI1 ITA) AND publication-date>=20261129",
            Body(http.Requests[0]).GetProperty("query").GetString());
    }

    [Fact]
    public async Task Paginates_with_page_numbers_up_to_max_pages()
    {
        var http = Fetcher();
        await Run(http);

        Assert.Equal(2, http.Requests.Count); // totale 121, pageSize 3, ma maxPages=2
        Assert.Equal(new[] { 1, 2 }, http.Requests.Select(r => Body(r).GetProperty("page").GetInt32()));
    }

    [Fact]
    public async Task Stops_on_empty_page_and_when_total_is_reached()
    {
        // Totale dichiarato 121 (non raggiunto): la terminazione e' sulla pagina 3 vuota (pagina oltre la fine = notices []).
        var empty = Fetcher();
        var items = await Run(empty, """{"pageSize":3,"maxPages":50}""");
        Assert.Equal(3, items.OfType<BandoCandidate>().Count());
        Assert.Equal(3, empty.Requests.Count);

        // Totale raggiunto: nessuna richiesta oltre.
        var total = new FixturePoliteFetcher().Map(Endpoint, FixtureResponse.Text(
            """{"notices":[{"publication-number":"1-2026","notice-type":"cn-standard"}],"totalNoticeCount":1,"timedOut":false}"""));
        Assert.Single(await Run(total, """{"pageSize":1,"maxPages":50}"""));
        Assert.Single(total.Requests);

        var none = new FixturePoliteFetcher().Map(Endpoint, FixtureResponse.Text("""{"notices":[],"totalNoticeCount":0,"iterationNextToken":null,"timedOut":false}"""));
        Assert.Empty(await Run(none));
        Assert.Single(none.Requests);
    }

    // ---- mappatura ----

    [Fact]
    public async Task Maps_only_open_notice_types_to_bandi()
    {
        var items = await Run(Fetcher());
        var bandi = items.OfType<BandoCandidate>().ToList();

        // cn-standard: 386255-2026 (Sabaudia), 391316-2026 (Finale Ligure), 417477-2026 (ENIT). can-* escluse.
        Assert.Equal(new[] { "386255-2026", "391316-2026", "417477-2026" }, bandi.Select(b => b.ExternalId));
    }

    [Fact]
    public async Task Bando_fields_are_mapped_from_the_real_payload()
    {
        var bandi = (await Run(Fetcher())).OfType<BandoCandidate>().ToList();
        var enit = bandi.Single(b => b.ExternalId == "417477-2026");

        Assert.StartsWith("Procedura di gara aperta ai sensi degli artt. 59 e 71", enit.Title);
        Assert.Equal("https://ted.europa.eu/it/notice/-/detail/417477-2026", enit.SourceUrl);
        Assert.Equal("ENIT SpA", enit.IssuerName);
        Assert.Equal("Stazione appaltante", enit.IssuerType);
        Assert.Equal(new DateTime(2026, 6, 18, 0, 0, 0, DateTimeKind.Utc), enit.PublishedAt);
        Assert.Equal(new DateTime(2026, 7, 19, 0, 0, 0, DateTimeKind.Utc), enit.Deadline);
        Assert.Equal(Destinatario.Compagnia, enit.Destinatario);
        Assert.Null(enit.ApplicationUrl);
        Assert.Contains("CPV: 79956000, 79952000", enit.BodyText);
        Assert.Contains("ITI43", enit.BodyText);
        Assert.Contains("30000000 EUR", enit.BodyText);
    }

    [Fact]
    public async Task Html_entities_in_titles_are_decoded_and_missing_deadline_stays_null()
    {
        var bandi = (await Run(Fetcher())).OfType<BandoCandidate>().ToList();
        var sabaudia = bandi.Single(b => b.ExternalId == "386255-2026");

        Assert.Contains("affidamento della Concessione", sabaudia.Title);
        Assert.DoesNotContain("&#8217;", sabaudia.Title + sabaudia.BodyText);
        Assert.Contains("’", sabaudia.Title);
        // Il deadline dei lotti con piu' date uguali e' unico; per le CAN non c'e' Bando, quindi nessuna scadenza inventata.
        Assert.Equal(new DateTime(2026, 7, 10, 0, 0, 0, DateTimeKind.Utc), sabaudia.Deadline);
    }

    [Fact]
    public async Task Leads_are_emitted_for_every_buyer_with_cf_and_signal()
    {
        var leads = (await Run(Fetcher())).OfType<LeadCandidate>().ToList();

        Assert.Equal(6, leads.Count);
        var cdp = leads.Single(l => l.Denominazione == "Cassa Depositi e Prestiti S.p.A.");
        Assert.Equal("80199230584", cdp.CodiceFiscale);
        Assert.Equal("Roma", cdp.Comune);
        Assert.Equal("ted:382616-2026", cdp.OriginRef);
        var signal = Assert.Single(cdp.Signals!);
        Assert.Equal("GaraSpettacolo", signal.Type);
        Assert.Equal("382616-2026", signal.Reference);
        Assert.Equal(new DateTime(2026, 6, 4, 0, 0, 0, DateTimeKind.Utc), signal.Date);
        Assert.Null(cdp.Regione);
        Assert.Null(cdp.Website);

        var sabaudia = leads.Single(l => l.Denominazione == "Comune di Sabaudia");
        Assert.Equal("http://www.comune.sabaudia.lt.it", sabaudia.Website);

        var palermo = leads.Single(l => l.Denominazione == "Comune di Palermo");
        Assert.Equal("PALERMO", palermo.Comune);
        Assert.Equal("PA", palermo.Provincia);
    }

    [Fact]
    public async Task Leads_are_not_emitted_without_emitLeads()
    {
        var items = await Run(Fetcher(), """{"pageSize":3,"maxPages":2}""");
        Assert.DoesNotContain(items, i => i is LeadCandidate);
        Assert.Equal(3, items.OfType<BandoCandidate>().Count());
    }

    [Fact]
    public async Task Natural_person_buyer_is_discarded_and_cf_of_foreign_buyer_is_ignored()
    {
        const string json = """
            {"notices":[
              {"publication-number":"1-2026","notice-type":"cn-standard","organisation-name-buyer":{"ita":["Mario Rossi"]},"organisation-identifier-buyer":["RSSMRA80A01H501U"],"buyer-country":["ITA"]},
              {"publication-number":"2-2026","notice-type":"cn-standard","organisation-name-buyer":{"eng":["Foreign Buyer"]},"organisation-identifier-buyer":["12345678901"],"buyer-country":["FRA"]}
            ],"totalNoticeCount":2,"iterationNextToken":null,"timedOut":false}
            """;
        var items = await Run(new FixturePoliteFetcher().Map(Endpoint, FixtureResponse.Text(json)));

        var lead = Assert.Single(items.OfType<LeadCandidate>());
        Assert.Equal("Foreign Buyer", lead.Denominazione);
        Assert.Null(lead.CodiceFiscale);
        Assert.Equal(2, items.OfType<BandoCandidate>().Count()); // il bando resta, solo il lead e' scartato
    }

    [Fact]
    public async Task Missing_fields_are_null_never_invented_and_url_falls_back_to_canonical()
    {
        const string json = """{"notices":[{"publication-number":"9-2026","notice-type":"cn-standard"}],"totalNoticeCount":1}""";
        var b = Assert.Single((await Run(new FixturePoliteFetcher().Map(Endpoint, FixtureResponse.Text(json)))).OfType<BandoCandidate>());

        Assert.Equal("9-2026", b.Title); // nessun titolo: si usa solo l'identificativo
        Assert.Equal("https://ted.europa.eu/en/notice/-/detail/9-2026", b.SourceUrl);
        Assert.Null(b.Deadline);
        Assert.Null(b.PublishedAt);
        Assert.Null(b.IssuerName);
    }

    [Fact]
    public async Task Duplicate_notices_across_pages_are_emitted_once()
    {
        var http = new FixturePoliteFetcher().Map(Endpoint, FixtureResponse.File("Connectors/ted-v3/page1.json"));
        var items = await Run(http); // la stessa pagina e' restituita due volte

        Assert.Single(items.OfType<BandoCandidate>());
        Assert.Equal(3, items.OfType<LeadCandidate>().Count());
    }

    // ---- errori ----

    [Theory]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(503)]
    public async Task Http_errors_map_to_Http_failure(int status)
    {
        var http = new FixturePoliteFetcher().Map(Endpoint, FixtureResponse.Status(status));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http));
        Assert.Equal(ConnectorFailureKind.Http, ex.Kind);
        Assert.Contains($"HTTP {status}", ex.Message);
    }

    [Fact]
    public async Task Bad_request_reports_the_api_message()
    {
        var http = new FixturePoliteFetcher().Map(Endpoint, FixtureResponse.Text(
            """{"message":"Syntax error in expert query at line 1, col 23","error":{"type":"QUERY_SYNTAX_ERROR"}}""", status: 400));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http));
        Assert.Equal(ConnectorFailureKind.Http, ex.Kind);
        Assert.Contains("Syntax error in expert query", ex.Message);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"foo":1}""")]
    [InlineData("""{"notices":"x"}""")]
    [InlineData("")]
    public async Task Malformed_response_is_Parse_failure(string body)
    {
        var http = new FixturePoliteFetcher().Map(Endpoint, FixtureResponse.Text(body));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task Schema_drift_is_Parse_failure_after_emitting_recognized_items()
    {
        const string json = """
            {"notices":[{"publication-number":"1-2026","notice-type":"cn-standard"},{"renamed-field":"x"}],"totalNoticeCount":2}
            """;
        var items = new List<ConnectorItem>();
        var ctx = ConnectorTestContext.Create(new FixturePoliteFetcher().Map(Endpoint, FixtureResponse.Text(json)), C.Seeds[0], TedConnector.Type, optionsJson: Options());
        var ex = await Assert.ThrowsAsync<ConnectorException>(async () =>
        {
            await foreach (var i in C.FetchAsync(ctx, CancellationToken.None)) items.Add(i);
        });
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
        Assert.NotEmpty(items); // il runner lo traduce in Partial
    }

    [Fact]
    public async Task Server_side_timeout_is_Timeout_failure()
    {
        var http = new FixturePoliteFetcher().Map(Endpoint, FixtureResponse.Text("""{"notices":[],"totalNoticeCount":0,"timedOut":true}"""));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http));
        Assert.Equal(ConnectorFailureKind.Timeout, ex.Kind);
    }

    [Fact]
    public async Task Tls_failure_from_the_fetcher_propagates_without_retry()
    {
        var http = new FixturePoliteFetcher().MapRequest((_, _) => true,
            (_, _) => throw new ConnectorException(ConnectorFailureKind.Tls, "Certificato TLS non valido"));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http));
        Assert.Equal(ConnectorFailureKind.Tls, ex.Kind);
        Assert.Single(http.Requests);
    }

    // ---- options e seed ----

    [Theory]
    [InlineData("""{"cpv":[]}""")]
    [InlineData("""{"cpv":["92312000) OR (1=1"]}""")]
    [InlineData("""{"placeOfPerformance":["IT*; DROP"]}""")]
    [InlineData("""{"placeOfPerformance":[]}""")]
    [InlineData("""{"pageSize":251}""")]
    [InlineData("""{"pageSize":0}""")]
    [InlineData("""{"overlapDays":31}""")]
    [InlineData("""{"languages":[]}""")]
    [InlineData("""{"unknownOption":1}""")]
    public void Invalid_options_are_rejected_with_Config_failure(string json)
    {
        var ex = Assert.Throws<ConnectorException>(() => C.ValidateOptions(json));
        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
    }

    [Fact]
    public void Seed_declares_q1_q7_defaults_and_is_valid()
    {
        var s = Assert.Single(C.Seeds);
        Assert.Equal(DataSourceKind.Bando, s.Kind);
        Assert.Equal(Endpoint, s.BaseUrl);
        Assert.Equal(10080, s.IntervalMinutes);
        Assert.Equal(UserAgentPolicy.Honest, s.UserAgentPolicy);
        Assert.Equal(ConnectorOutputs.Bando | ConnectorOutputs.Lead, C.Outputs);
        C.ValidateOptions(s.OptionsJson);
        var o = ParseOptions<TedOptions>(s.OptionsJson);
        Assert.Equal(new[] { "92312000", "923*", "79952000" }, o.Cpv);
        Assert.Equal(new[] { "IT*" }, o.PlaceOfPerformance);
        Assert.Equal(Destinatario.Compagnia, o.DefaultDestinatario);
        Assert.True(o.EmitLeads);
        Assert.Equal("opportunity", o.ScoringProfile);
        Assert.Contains("2026-12-09", s.Notes);
    }

    private static T ParseOptions<T>(string? json) where T : new() => ConnectorOptionsJson.Parse<T>(json);
}
