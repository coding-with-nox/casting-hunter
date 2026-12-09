using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure;
using CastingRadar.Infrastructure.Connectors.AnacPvl;
using Microsoft.Extensions.DependencyInjection;
using static CastingRadar.Infrastructure.Tests.Connectors.AnacPvl.AnacPvlTestSupport;

namespace CastingRadar.Infrastructure.Tests.Connectors.AnacPvl;

public class AnacPvlConnectorTests
{
    private readonly AnacPvlConnector _c = new();

    private FakeFetcher FixtureFetcher() => new(url =>
        FakeFetcher.Json(TokenOf(url) == "" ? Fixture("page1.json") : Fixture("page2.json")));

    // ---- nominale, paginazione, mappatura ----

    [Fact]
    public async Task Nominal_two_pages_follow_pagination_token_and_emit_bandi_and_leads()
    {
        var http = FixtureFetcher();
        var items = await Drain(_c, Ctx(_c, http, FixtureOptions));

        Assert.Equal(2, http.Requests.Count); // count=7: dopo 5+2 non chiede una terza pagina
        Assert.Equal("", TokenOf(http.Requests[0]));
        Assert.Equal("TOKEN-PAGINA-1-OPACO", TokenOf(http.Requests[1]));
        Assert.Contains("direzionePaginazione=AVANTI", http.Requests[1].Query);
        Assert.Equal(5, items.OfType<BandoCandidate>().Count()); // Zetema, Petruzzelli, Tolmezzo(indagine), Foiano, rettifica Zetema
        Assert.Equal(8, items.OfType<LeadCandidate>().Count());  // 7 avvisi, Tolmezzo ha 2 committenti
    }

    [Fact]
    public async Task Request_url_matches_researched_endpoint_shape()
    {
        var http = FixtureFetcher();
        await Drain(_c, Ctx(_c, http, FixtureOptions));

        var u = http.Requests[0];
        Assert.Equal("pubblicitalegale.anticorruzione.it", u.Host);
        Assert.Equal("/api/v0/avvisi-full-text-search", u.AbsolutePath);
        var q = System.Web.HttpUtility.ParseQueryString(u.Query);
        Assert.Equal("92312000,923*,79952000", q["cpv"]);
        Assert.Equal("5", q["size"]);
        Assert.Equal("0", q["page"]);
        Assert.Equal("10/09/2026", q["dataPubblicazioneStart"]); // 90 giorni prima del 2026-12-09
        Assert.Equal("09/12/2026", q["dataPubblicazioneEnd"]);
    }

    [Fact]
    public async Task Bando_mapping_field_by_field()
    {
        var items = await Drain(_c, Ctx(_c, FixtureFetcher(), FixtureOptions));
        var b = items.OfType<BandoCandidate>().First(x => x.IssuerName == "ZETEMA PROGETTO CULTURA SRL" && x.ExternalId!.StartsWith("0ba52e45"));

        Assert.StartsWith("PROCEDURA APERTA, SUDDIVISA IN QUATTRO LOTTI", b.Title);
        Assert.Equal("0ba52e45-d4e4-480a-acf2-ce4651f45bf6", b.ExternalId);
        Assert.Equal("https://pubblicitalegale.anticorruzione.it/bandi/0ba52e45-d4e4-480a-acf2-ce4651f45bf6", b.SourceUrl);
        Assert.Equal("https://gareappalti.zetema.it/PortaleAppalti/it/procedure/codice/G04325", b.ApplicationUrl);
        Assert.Equal(new DateTime(2026, 8, 10, 6, 0, 0, DateTimeKind.Utc), b.PublishedAt!.Value.AddMilliseconds(-b.PublishedAt.Value.Millisecond));
        Assert.Equal(new DateTime(2026, 9, 22, 10, 0, 0, DateTimeKind.Utc), b.Deadline);
        Assert.Equal(DateTimeKind.Utc, b.Deadline!.Value.Kind);
        Assert.Equal("Roma", b.Location);
        Assert.Equal(Destinatario.Compagnia, b.Destinatario);
        Assert.Equal("Stazione appaltante", b.IssuerType);
        Assert.Null(b.Discipline);
        Assert.Null(b.Role);
        Assert.Contains("CIG BCA571AA2F", b.BodyText);
        Assert.Contains("ZETEMA PROGETTO CULTURA SRL (CF 05625051007)", b.BodyText);
        Assert.Contains("importo stimato 772200 EUR", b.BodyText);
    }

    [Fact]
    public async Task Html_entities_in_titles_are_decoded()
    {
        var items = await Drain(_c, Ctx(_c, FixtureFetcher(), FixtureOptions));
        var b = items.OfType<BandoCandidate>().Single(x => x.IssuerName!.Contains("PETRUZZELLI"));
        Assert.DoesNotContain("&#", b.Title);
        Assert.Contains("’", b.Title);
        Assert.Equal("https://fondazionepetruzzelli.tuttogare.it/gare/dettaglio.php?codice=2160", b.ApplicationUrl);
    }

    [Fact]
    public async Task Indagine_di_mercato_is_a_bando_with_both_committenti_as_leads_and_fallback_title()
    {
        var items = await Drain(_c, Ctx(_c, FixtureFetcher(), FixtureOptions));
        var b = items.OfType<BandoCandidate>().Single(x => x.ExternalId!.StartsWith("ac2ac5c4"));
        Assert.StartsWith("(26-9919)", b.Title); // titolo null => descrizione
        Assert.Contains("/avvisi/", b.SourceUrl); // ALTRI_AVVISI nella mappa ANAC
        Assert.Equal("Tolmezzo (Udine)", b.Location);
        Assert.Equal(new DateTime(2026, 3, 4, 9, 0, 0, DateTimeKind.Utc), b.Deadline);

        var leads = items.OfType<LeadCandidate>().Where(l => l.OriginRef == "pvl:" + b.ExternalId).ToList();
        Assert.Equal(["COMUNE DI TOLMEZZO", "COMUNITA' DI MONTAGNA DELLA CARNIA"], leads.Select(l => l.Denominazione).Order().ToList());
    }

    [Fact]
    public async Task Esito_and_modifica_produce_leads_only_not_bandi()
    {
        var items = await Drain(_c, Ctx(_c, FixtureFetcher(), FixtureOptions));
        Assert.DoesNotContain(items.OfType<BandoCandidate>(), b => b.IssuerName is "COMUNE DI AVELLINO" or "COMUNE DI AUSTIS");

        var lead = items.OfType<LeadCandidate>().Single(l => l.Denominazione == "COMUNE DI AVELLINO");
        Assert.Equal("00184530640", lead.CodiceFiscale);
        Assert.Null(lead.Comune); // il luogo dell'avviso e' di esecuzione, non la sede dell'ente
        Assert.Null(lead.Provincia);
        Assert.Null(lead.Regione);
        Assert.Equal("Stazione appaltante", lead.Tipologia);
        Assert.StartsWith("https://pubblicitalegale.anticorruzione.it/esiti/", lead.SourceUrl);
        var s = Assert.Single(lead.Signals!);
        Assert.Equal("GaraSpettacolo", s.Type);
        Assert.False(string.IsNullOrEmpty(s.Reference)); // CIG
        Assert.NotNull(s.Date);
        Assert.StartsWith("Risultati:", s.Description);
    }

    [Fact]
    public async Task Rettifica_has_its_own_external_id()
    {
        var items = await Drain(_c, Ctx(_c, FixtureFetcher(), FixtureOptions));
        var ids = items.OfType<BandoCandidate>().Select(b => b.ExternalId).ToList();
        Assert.Contains("4236706c-229a-4f53-9a40-717941de4096", ids);
        Assert.Equal(ids.Count, ids.Distinct().Count());
        var r = items.OfType<BandoCandidate>().Single(b => b.ExternalId!.StartsWith("4236706c"));
        Assert.Contains("Rettifica", r.BodyText);
    }

    [Fact]
    public async Task EmitLeads_false_emits_only_bandi()
    {
        var items = await Drain(_c, Ctx(_c, FixtureFetcher(), """{"pageSize":5,"defaultDestinatario":"Compagnia"}"""));
        Assert.Empty(items.OfType<LeadCandidate>());
        Assert.Equal(5, items.OfType<BandoCandidate>().Count());
    }

    [Fact]
    public async Task Destinatario_is_null_without_option()
    {
        var items = await Drain(_c, Ctx(_c, FixtureFetcher(), """{"pageSize":5}"""));
        Assert.All(items.OfType<BandoCandidate>(), b => Assert.Null(b.Destinatario));
    }

    [Fact]
    public async Task Missing_fields_stay_null_never_invented()
    {
        var body = Page([Notice(luogoNuts: null, luogoIstat: null, scadenza: null, cf: null)]);
        var http = new FakeFetcher(_ => FakeFetcher.Json(body));
        var items = await Drain(_c, Ctx(_c, http, """{"emitLeads":true}"""));
        var b = Assert.Single(items.OfType<BandoCandidate>());
        Assert.Null(b.Location);
        Assert.Null(b.Deadline);
        Assert.Null(b.ApplicationUrl);
        var l = Assert.Single(items.OfType<LeadCandidate>());
        Assert.Null(l.CodiceFiscale);
        Assert.Null(l.Website);
    }

    // ---- paginazione / finestra ----

    [Fact]
    public async Task Empty_page_ends_without_items_or_error()
    {
        var http = new FakeFetcher(_ => FakeFetcher.Json(Page([], count: 0)));
        var items = await Drain(_c, Ctx(_c, http));
        Assert.Empty(items);
        Assert.Single(http.Requests);
    }

    [Fact]
    public async Task Pagination_stops_when_token_is_missing_or_repeated()
    {
        var calls = 0;
        var http = new FakeFetcher(_ =>
        {
            calls++;
            return FakeFetcher.Json(Page([Notice(id: $"id-{calls}")], count: 100, lastToken: "SAME"));
        });
        var items = await Drain(_c, Ctx(_c, http, """{"pageSize":1}"""));
        Assert.Equal(2, calls); // 1a pagina senza token, 2a con SAME, poi stesso token => stop
        Assert.Equal(2, items.OfType<BandoCandidate>().Count());
    }

    [Fact]
    public async Task MaxPages_is_respected()
    {
        var http = new FakeFetcher(_ => FakeFetcher.Json(Page([Notice(id: Guid.NewGuid().ToString())], count: 1000, lastToken: Guid.NewGuid().ToString())));
        await Drain(_c, Ctx(_c, http, """{"pageSize":1,"maxPages":3}"""));
        Assert.Equal(3, http.Requests.Count);
    }

    [Fact]
    public async Task Duplicate_notice_ids_across_pages_emitted_once()
    {
        var n = Notice(id: "dup");
        var http = new FakeFetcher(u => FakeFetcher.Json(Page([n], count: 2, lastToken: TokenOf(u) == "" ? "A" : "B")));
        var items = await Drain(_c, Ctx(_c, http, """{"pageSize":1}"""));
        Assert.Single(items.OfType<BandoCandidate>());
    }

    [Fact]
    public async Task Incremental_window_uses_since_minus_overlap()
    {
        var http = new FakeFetcher(_ => FakeFetcher.Json(Page([], 0)));
        await Drain(_c, Ctx(_c, http, null, since: new DateTime(2026, 12, 5, 3, 0, 0, DateTimeKind.Utc)));
        var q = System.Web.HttpUtility.ParseQueryString(http.Requests[0].Query);
        Assert.Equal("03/12/2026", q["dataPubblicazioneStart"]); // 5 dicembre - overlapDays(2)
    }

    // ---- filtri ----

    [Fact]
    public async Task LuogoContains_filters_client_side_case_insensitive()
    {
        var items = await Drain(_c, Ctx(_c, FixtureFetcher(), """{"pageSize":5,"emitLeads":true,"luogoContains":["tolmezzo"]}"""));
        var b = Assert.Single(items.OfType<BandoCandidate>());
        Assert.StartsWith("(26-9919)", b.Title);
        Assert.Equal(2, items.OfType<LeadCandidate>().Count());
    }

    [Fact]
    public async Task Natural_person_stazione_appaltante_is_discarded_unless_allowed()
    {
        var body = Page([Notice(cf: "RSSMRA80A01H501U", denominazione: "ENTE PERSONA SINTETICO")]);
        var http = new FakeFetcher(_ => FakeFetcher.Json(body));

        var dropped = await Drain(_c, Ctx(_c, http, """{"emitLeads":true}"""));
        Assert.Empty(dropped.OfType<LeadCandidate>());
        Assert.Single(dropped.OfType<BandoCandidate>());

        var kept = await Drain(_c, Ctx(_c, http, """{"emitLeads":true,"allowNaturalPersons":true}"""));
        Assert.Single(kept.OfType<LeadCandidate>());
    }

    [Fact]
    public async Task Oscurati_notices_are_skipped_without_drift_error()
    {
        var body = Page([Notice(id: "a", oscurato: true), Notice(id: "b")]);
        var items = await Drain(_c, Ctx(_c, new FakeFetcher(_ => FakeFetcher.Json(body))));
        Assert.Equal("b", Assert.Single(items.OfType<BandoCandidate>()).ExternalId);
    }

    // ---- errori e deriva di schema ----

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("""{"foo":1}""")]
    [InlineData("""{"content":"x"}""")]
    public async Task Malformed_response_is_Parse_exception_not_crash(string body)
    {
        var http = new FakeFetcher(_ => FakeFetcher.Json(body));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Drain(_c, Ctx(_c, http)));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task Schema_drift_with_results_but_nothing_recognised_fails_with_Parse()
    {
        // Risultati presenti ma forma cambiata (niente idAvviso/templates).
        var body = """{"content":[{"id":"x","titolo":"y"},{"id":"z"}],"count":2.0,"lastPaginationToken":"T"}""";
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Drain(_c, Ctx(_c, new FakeFetcher(_ => FakeFetcher.Json(body)))));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
        Assert.Contains("schema non riconosciuto", ex.Message);
    }

    [Fact]
    public async Task Partial_drift_emits_recognised_items_then_throws_Parse_at_the_end()
    {
        var body = Page([Notice(id: "ok"), """{"idAvviso":"bad","templates":[]}"""]);
        var ctx = Ctx(_c, new FakeFetcher(_ => FakeFetcher.Json(body)));
        var emitted = new List<ConnectorItem>();
        var ex = await Assert.ThrowsAsync<ConnectorException>(async () =>
        {
            await foreach (var i in _c.FetchAsync(ctx, CancellationToken.None)) emitted.Add(i);
        });
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
        Assert.Single(emitted.OfType<BandoCandidate>()); // gli item riconosciuti sono usciti prima dell'errore => run Partial
    }

    [Theory]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(503)]
    public async Task Http_errors_map_to_ConnectorFailureKind_Http(int status)
    {
        var http = new FakeFetcher(_ => FakeFetcher.Status(status));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Drain(_c, Ctx(_c, http)));
        Assert.Equal(ConnectorFailureKind.Http, ex.Kind);
        Assert.Equal($"HTTP {status}", ex.Message);
    }

    [Theory]
    [InlineData(ConnectorFailureKind.Tls)]
    [InlineData(ConnectorFailureKind.Timeout)]
    [InlineData(ConnectorFailureKind.Blocked)]
    public async Task Fetcher_exceptions_propagate_unchanged(ConnectorFailureKind kind)
    {
        var http = new FakeFetcher(_ => throw new ConnectorException(kind, "boom"));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Drain(_c, Ctx(_c, http)));
        Assert.Equal(kind, ex.Kind);
    }

    // ---- opzioni, seed, registrazione ----

    [Theory]
    [InlineData("""{"cpvv":["92312000"]}""")]       // membro sconosciuto
    [InlineData("""{"cpv":[]}""")]
    [InlineData("""{"cpv":["abc"]}""")]
    [InlineData("""{"pageSize":0}""")]
    [InlineData("""{"pageSize":500}""")]
    [InlineData("""{"overlapDays":-1}""")]
    [InlineData("""{"maxPages":0}""")]
    [InlineData("""{"bandoTipologie":[""]}""")]
    [InlineData("{broken")]
    public void ValidateOptions_rejects_invalid_with_Config(string json)
    {
        var ex = Assert.Throws<ConnectorException>(() => _c.ValidateOptions(json));
        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("""{"cpv":["92312000","923*","79952000"],"luogoContains":["Toscana"],"maxPages":10}""")]
    public void ValidateOptions_accepts_valid(string? json) => _c.ValidateOptions(json);

    [Fact]
    public async Task Invalid_options_at_fetch_time_are_Config_error()
    {
        var http = new FakeFetcher(_ => FakeFetcher.Json(Page([])));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Drain(_c, Ctx(_c, http, """{"pageSize":0}""")));
        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
        Assert.Empty(http.Requests);
    }

    [Fact]
    public void Seed_is_complete_and_declares_documented_browser_exception()
    {
        Assert.Equal("anac-pvl", _c.ConnectorType);
        Assert.Equal(DataSourceKind.Bando, _c.Kind);
        Assert.Equal(ConnectorOutputs.Bando | ConnectorOutputs.Lead, _c.Outputs);

        var s = Assert.Single(_c.Seeds);
        Assert.Equal(DataSourceKind.Bando, s.Kind);
        Assert.Equal("https://pubblicitalegale.anticorruzione.it", s.BaseUrl);
        Assert.Equal(UserAgentPolicy.Browser, s.UserAgentPolicy);
        Assert.False(string.IsNullOrWhiteSpace(s.UserAgentExceptionReason));
        Assert.Equal(RobotsPolicy.Respect, s.RobotsPolicy);
        Assert.Equal(ScheduleMode.Interval, s.ScheduleMode);
        Assert.Equal(1440, s.IntervalMinutes);
        Assert.Equal(SourceRegion.Italy, s.Region);
        Assert.Null(s.Regione); // Q7: tutta Italia
        Assert.Contains("robots.txt", s.Notes);
        Assert.Contains("2026-12-09", s.Notes);
        Assert.False(string.IsNullOrWhiteSpace(s.LicenseNotes));

        _c.ValidateOptions(s.OptionsJson);
        var o = ConnectorOptionsJson.Parse<AnacPvlOptions>(s.OptionsJson);
        Assert.Equal(Destinatario.Compagnia, o.DefaultDestinatario);
        Assert.True(o.EmitLeads);
        Assert.Equal("opportunity", o.ScoringProfile);
        Assert.Equal(["92312000", "923*", "79952000"], o.Cpv);

        // ToEntity rispetta gli invarianti (Browser richiede reason): non deve lanciare.
        var e = s.ToEntity(_c.ConnectorType);
        Assert.Equal("anac-pvl", e.ConnectorType);
    }

    [Fact]
    public void Connector_is_discovered_by_assembly_scan()
    {
        var services = new ServiceCollection();
        services.AddConnectors();
        Assert.Contains(services, d => d.ServiceType == typeof(IDataSourceConnector) && d.ImplementationType == typeof(AnacPvlConnector));
    }

    [Fact]
    public void Connector_has_no_forbidden_dependencies()
    {
        var ctors = typeof(AnacPvlConnector).GetConstructors();
        Assert.All(ctors, c => Assert.Empty(c.GetParameters()));
        var src = File.ReadAllText(Path.Combine(RepoRoot(), "src", "CastingRadar.Infrastructure", "Connectors", "AnacPvl", "AnacPvlConnector.cs"));
        Assert.DoesNotContain("HttpClient", src);
        Assert.DoesNotContain("DbContext", src);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CastingRadar.slnx"))) dir = dir.Parent;
        return dir!.FullName;
    }
}
