using System.Runtime.CompilerServices;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.OpenCoesione;
using CastingRadar.Infrastructure.Tests.Connectors.TestKit;
using Microsoft.Extensions.Logging.Abstractions;

namespace CastingRadar.Infrastructure.Tests.Connectors.OpenCoesione;

public class OpenCoesioneConnectorTests
{
    private const string First =
        "https://opencoesione.gov.it/it/api/progetti/?format=json&tema=cultura-e-turismo&territorio=toscana-regione";
    private const string Second =
        "https://opencoesione.gov.it/it/api/progetti/?format=json&page=2&tema=cultura-e-turismo&territorio=toscana-regione";

    private readonly OpenCoesioneConnector _c = new();

    private static string SourcePath([CallerFilePath] string p = "") => p;
    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(SourcePath())!, "Fixtures", name));

    private FixturePoliteFetcher TwoPages() => new FixturePoliteFetcher()
        .Map(First, FixtureResponse.Text(Fixture("page1.json")))
        .Map(Second, FixtureResponse.Text(Fixture("page2.json")));

    private Task<List<ConnectorItem>> Run(IPoliteFetcher http, string? options = null) =>
        ConnectorTestContext.ToListAsync(_c.FetchAsync(
            ConnectorTestContext.Create(http, _c.Seeds[0], OpenCoesioneConnector.Type, optionsJson: options), CancellationToken.None));

    [Fact]
    public async Task Nominal_two_pages_follow_next_and_emit_leads_with_signal()
    {
        var http = TwoPages();
        var leads = (await Run(http)).OfType<LeadCandidate>().ToList();

        Assert.Equal([First, Second], http.RequestedUrls.Select(u => u.AbsoluteUri));
        Assert.Equal("application/json", http.Requests[0].Accept);
        // 7 progetti, un ente beneficiario/attuatore ciascuno (il Programmatore e' escluso).
        Assert.Equal(7, leads.Count);
        Assert.DoesNotContain(leads, l => l.Denominazione is "REGIONE TOSCANA");
        Assert.DoesNotContain(leads, l => l.Denominazione.StartsWith("MINISTERO"));
    }

    [Fact]
    public async Task Lead_mapping_field_by_field_and_absent_fields_are_null()
    {
        var leads = (await Run(TwoPages())).OfType<LeadCandidate>().ToList();
        var l = leads.First(x => x.OriginRef == "opencoesione:6TO395827");

        Assert.Equal("COMUNE DI FIRENZE", l.Denominazione);
        Assert.Null(l.CodiceFiscale);
        Assert.Null(l.Comune);
        Assert.Null(l.Provincia);
        Assert.Null(l.Regione);
        Assert.Null(l.Website);
        Assert.Null(l.Tipologia);
        Assert.Equal("https://opencoesione.gov.it/it/progetti/6to395827/", l.SourceUrl);
        var s = Assert.Single(l.Signals!);
        Assert.Equal("ProgettoCoesione", s.Type);
        Assert.Equal("6TO395827", s.Reference);
        Assert.Null(s.Date);
        Assert.StartsWith("Parco della musica - Realizzazione I lotto", s.Description);
        Assert.Contains("finanziamento pubblico 156362795.71 EUR", s.Description);
        Assert.Contains("ciclo 2007-2013", s.Description);
    }

    [Fact]
    public async Task Attuatore_only_entity_is_a_lead()
    {
        var leads = (await Run(TwoPages())).OfType<LeadCandidate>().ToList();
        Assert.Contains(leads, l => l.Denominazione == "COMUNE DI CARRARA"); // ruolo solo "Attuatore" nella pagina 2
    }

    [Fact]
    public async Task Roles_option_restricts_leads()
    {
        var leads = (await Run(TwoPages(), """{"roles":["Beneficiario"]}""")).OfType<LeadCandidate>().ToList();
        Assert.DoesNotContain(leads, l => l.Denominazione == "COMUNE DI CARRARA");
        Assert.Contains(leads, l => l.Denominazione == "Gallerie degli Uffizi");
    }

    [Fact]
    public async Task Max_pages_caps_the_pagination()
    {
        var http = TwoPages();
        var items = await Run(http, """{"maxPages":1}""");
        Assert.Single(http.Requests);
        Assert.Equal(5, items.OfType<LeadCandidate>().Count());
    }

    [Fact]
    public async Task Territorio_and_tema_come_from_options_and_empty_territory_means_all_italy()
    {
        var http = new FixturePoliteFetcher().Map(_ => true, _ =>
            FixtureResponse.Text("""{"count":0,"next":null,"results":[]}"""));
        await Run(http, """{"tema":"ambiente","territorio":""}""");
        Assert.Equal("https://opencoesione.gov.it/it/api/progetti/?format=json&tema=ambiente", http.Requests[0].Url.AbsoluteUri);
    }

    [Fact]
    public async Task Empty_page_yields_nothing()
    {
        var http = new FixturePoliteFetcher().Map(First, FixtureResponse.Text("""{"count":0,"next":null,"results":[]}"""));
        Assert.Empty(await Run(http));
    }

    [Fact]
    public async Task Next_link_to_another_host_is_not_followed()
    {
        var page = """{"count":99,"next":"https://evil.example/it/api/progetti/?page=2","results":[]}""";
        var http = new FixturePoliteFetcher().Map(First, FixtureResponse.Text(page));
        await Run(http);
        Assert.Single(http.Requests);
    }

    [Fact]
    public async Task Natural_person_beneficiary_is_discarded_unless_allowed()
    {
        const string page = """
            {"count":2,"next":null,"results":[
             {"cod_locale_progetto":"P1","url":"https://opencoesione.gov.it/it/api/progetti/p1/?format=json","oc_titolo_progetto":"Contributo",
              "soggetti":[{"denominazione":"Mario Rossi","ruoli":["Beneficiario"]}]},
             {"cod_locale_progetto":"P2","url":"https://opencoesione.gov.it/it/api/progetti/p2/?format=json","oc_titolo_progetto":"Festival",
              "soggetti":[{"denominazione":"Rossi Mario","ruoli":["Beneficiario"]},{"denominazione":"Festival della Musica","ruoli":["Beneficiario"]}]}]}
            """;
        FixturePoliteFetcher Http() => new FixturePoliteFetcher().Map(First, FixtureResponse.Text(page));

        var names = (await Run(Http())).OfType<LeadCandidate>().Select(l => l.Denominazione).ToList();
        Assert.Equal(["Festival della Musica"], names);

        var all = (await Run(Http(), """{"allowNaturalPersons":true}""")).OfType<LeadCandidate>().Count();
        Assert.Equal(3, all);
    }

    [Theory]
    [InlineData("Mario Rossi", true)]
    [InlineData("ROSSI MARIO ANTONIO", true)]
    [InlineData("COMUNE DI FIRENZE", false)]
    [InlineData("Gallerie degli Uffizi", false)]
    [InlineData("TEATRO DELLA PERGOLA SRL", false)]
    [InlineData("Fondazione Vittoriano Bitossi", false)]
    [InlineData("ACCADEMIA W. HERMANS", false)]
    [InlineData("Pro Loco", true)] // ambiguo: scelta prudente di scarto (Q9), documentata
    public void Natural_person_heuristic(string name, bool expected) =>
        Assert.Equal(expected, OpenCoesioneConnector.LooksLikeNaturalPerson(name));

    [Fact]
    public async Task Malformed_json_is_parse_error()
    {
        var http = new FixturePoliteFetcher().Map(First, FixtureResponse.Text("<html>non json"));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task Json_without_results_is_parse_error()
    {
        var http = new FixturePoliteFetcher().Map(First, FixtureResponse.Text("""{"detail":"errore"}"""));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task Unrecognized_projects_throw_parse_after_emitting_valid_ones()
    {
        const string page = """
            {"count":2,"next":null,"results":[
             {"cod_locale_progetto":"P1","url":"https://opencoesione.gov.it/it/api/progetti/p1/?format=json","soggetti":[{"denominazione":"COMUNE DI SIENA","ruoli":["Beneficiario"]}]},
             {"campo_nuovo":"x"}]}
            """;
        var http = new FixturePoliteFetcher().Map(First, FixtureResponse.Text(page));
        var seen = new List<ConnectorItem>();
        var ex = await Assert.ThrowsAsync<ConnectorException>(async () =>
        {
            await foreach (var i in _c.FetchAsync(
                ConnectorTestContext.Create(http, _c.Seeds[0], OpenCoesioneConnector.Type), CancellationToken.None))
                seen.Add(i);
        });
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
        Assert.Single(seen); // il lead valido e' stato emesso: il run diventa Partial
    }

    [Theory]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(429)]
    [InlineData(503)]
    public async Task Http_errors_are_mapped_to_http_failure(int status)
    {
        var http = new FixturePoliteFetcher().Map(First, FixtureResponse.Status(status));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http));
        Assert.Equal(ConnectorFailureKind.Http, ex.Kind);
        Assert.Contains(status.ToString(), ex.Message);
    }

    [Theory]
    [InlineData("""{"tema":"Cultura E Turismo"}""")]
    [InlineData("""{"roles":[]}""")]
    [InlineData("""{"maxPages":0}""")]
    [InlineData("""{"sconosciuto":1}""")]
    public void Invalid_options_are_config_errors(string json)
    {
        var ex = Assert.Throws<ConnectorException>(() => _c.ValidateOptions(json));
        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
    }

    [Fact]
    public void Seed_is_complete_and_respects_crawl_delay()
    {
        var s = Assert.Single(_c.Seeds);
        _c.ValidateOptions(s.OptionsJson);
        Assert.Equal(DataSourceKind.Lead, s.Kind);
        Assert.Equal(RobotsPolicy.Respect, s.RobotsPolicy);
        Assert.Equal(UserAgentPolicy.Honest, s.UserAgentPolicy);
        Assert.Equal(20000, s.MinDelayMs);
        Assert.False(string.IsNullOrWhiteSpace(s.LicenseName));
        Assert.Contains("2026-12-09", s.Notes);
    }

    [Fact]
    public async Task Idempotent_second_run_creates_nothing_new()
    {
        var sink = new InMemoryLeadSink();
        async Task<List<LeadOutcome>> RunOnce()
        {
            var subs = (await Run(TwoPages())).OfType<LeadCandidate>()
                .Select(l => new LeadSubmission(l, new LeadProvenance(1, "oc", l.SourceUrl, DateTime.UtcNow, Reliability.DaVerificare, null, null)))
                .ToList();
            return (await sink.UpsertManyAsync(subs)).Select(r => r.Outcome).ToList();
        }
        var first = await RunOnce();
        var second = await RunOnce();
        Assert.Contains(LeadOutcome.Created, first);
        Assert.DoesNotContain(LeadOutcome.Created, second);
    }
}
