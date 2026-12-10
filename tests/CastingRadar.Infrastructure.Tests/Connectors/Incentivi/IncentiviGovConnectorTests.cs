using System.Security.Authentication;
using System.Text;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.Incentivi;
using CastingRadar.Infrastructure.Connectors.Runtime;
using CastingRadar.Infrastructure.Tests.Connectors.TestKit;
using Microsoft.Extensions.Logging.Abstractions;

namespace CastingRadar.Infrastructure.Tests.Connectors.Incentivi;

/// <summary>
/// WP6. Fixture: 8 righe reali di OpenData_Incentivi.csv/.json (catturato il 2026-12-09 da www.incentivitalia.gov.it, 6196 righe
/// nel file completo; testi lunghi troncati a 700 caratteri). Le 8 righe coprono: 5 pertinenti (ATECO 90/91 o settore Cultura
/// mirato), 1 chiusa nel 2024, 2 "per tutti" (elenco di 21 settori) che il filtro deve scartare.
/// </summary>
public class IncentiviGovConnectorTests
{
    private static readonly string Url = IncentiviGovConnector.DefaultUrl;
    private static readonly IncentiviGovConnector C = new();
    private const string CsvFixture = "Connectors/incentivi-gov/OpenData_Incentivi.sample.csv";
    private const string JsonFixture = "Connectors/incentivi-gov/OpenData_Incentivi.sample.json";

    private static readonly string[] ExpectedIds = { "8227", "3218", "6121", "7600", "7528" };

    private static FixturePoliteFetcher CsvFetcher() => new FixturePoliteFetcher().Map(Url, FixtureResponse.File(CsvFixture));

    private static async Task<List<BandoCandidate>> Run(IPoliteFetcher http, string? options = null)
    {
        var ctx = ConnectorTestContext.Create(http, C.Seeds[0], IncentiviGovConnector.Type, optionsJson: options);
        var items = await ConnectorTestContext.ToListAsync(C.FetchAsync(ctx, CancellationToken.None));
        return items.Select(i => Assert.IsType<BandoCandidate>(i)).ToList();
    }

    private static FixturePoliteFetcher InlineCsv(string rows) => new FixturePoliteFetcher().Map(Url, FixtureResponse.Text(
        "ID_Incentivo,Titolo,Link_istituzionale,Data_chiusura,Codici_ATECO,Settore_Attivita,Regioni,Tipologia_Soggetto,Link_piattaforma_domande\n" + rows));

    // ---- richiesta ----

    [Fact]
    public async Task Requests_the_csv_resource_in_streaming_with_a_size_cap_and_no_other_call()
    {
        var http = CsvFetcher();
        await Run(http);

        var req = Assert.Single(http.Requests);
        Assert.Equal(Url, req.Url.AbsoluteUri);
        Assert.Equal(HttpMethod.Get, req.Method);
        Assert.Equal("text/csv", req.Accept);
        Assert.Equal(100L * 1024 * 1024, req.Options!.MaxResponseBytes);
    }

    // ---- filtri ----

    [Fact]
    public async Task Default_filters_keep_targeted_culture_incentives_with_open_or_future_deadline()
    {
        var items = await Run(CsvFetcher());

        // 1756 chiuso nel 2024, 8993 e 8226 elencano tutti i settori: scartati.
        Assert.Equal(ExpectedIds.Order(), items.Select(i => i.ExternalId).Order());
    }

    [Fact]
    public async Task Json_resource_yields_the_same_candidates_as_csv()
    {
        var csv = await Run(CsvFetcher());
        var json = await Run(new FixturePoliteFetcher().Map(Url, FixtureResponse.File(JsonFixture)), """{"format":"json"}""");

        Assert.Equal(csv.Select(c => c.ExternalId), json.Select(c => c.ExternalId));
        Assert.Equal(csv.Select(c => c.Title), json.Select(c => c.Title));
        Assert.Equal(csv.Select(c => c.Deadline), json.Select(c => c.Deadline));
        Assert.Equal(csv.Select(c => c.Location), json.Select(c => c.Location));
        Assert.Equal(csv.Select(c => c.Destinatario), json.Select(c => c.Destinatario));
        Assert.Equal(csv.Select(c => c.BodyText), json.Select(c => c.BodyText));
    }

    [Fact]
    public async Task Json_request_asks_for_json()
    {
        var http = new FixturePoliteFetcher().Map(Url, FixtureResponse.File(JsonFixture));
        await Run(http, """{"format":"json"}""");
        Assert.Equal("application/json", http.Requests.Single().Accept);
    }

    [Fact]
    public async Task Region_filter_keeps_incentives_listing_the_region_and_those_without_regions()
    {
        Assert.Equal(new[] { "7528" }, (await Run(CsvFetcher(), """{"regioni":["Piemonte"]}""")).Select(i => i.ExternalId));
        Assert.Equal(new[] { "3218", "6121" }, (await Run(CsvFetcher(), """{"regioni":["sardegna"]}""")).Select(i => i.ExternalId).Order());
        Assert.Empty(await Run(CsvFetcher(), """{"regioni":["Toscana"]}"""));
    }

    [Fact]
    public async Task Incentives_without_closing_date_can_be_excluded()
    {
        var items = await Run(CsvFetcher(), """{"includeWithoutDeadline":false}""");
        Assert.DoesNotContain(items, i => i.ExternalId == "6121");
        Assert.Equal(4, items.Count);
    }

    [Fact]
    public async Task Ateco_only_filter_matches_prefix_across_ateco_2007_and_2025_lists()
    {
        // 3218 elenca 91.xx (ATECO 2007 senza prefisso), 7600 elenca 90.xx con prefisso "ATECO 2007:".
        Assert.Equal(new[] { "7600" }, (await Run(CsvFetcher(), """{"atecoPrefixes":["90"],"settori":[]}""")).Select(i => i.ExternalId));
        Assert.Equal(new[] { "3218" }, (await Run(CsvFetcher(), """{"atecoPrefixes":["91.0"],"settori":[]}""")).Select(i => i.ExternalId));
    }

    [Fact]
    public async Task Wider_listed_sector_threshold_admits_generalist_incentives()
    {
        var items = await Run(CsvFetcher(), """{"maxListedSettori":25}""");
        Assert.Contains(items, i => i.ExternalId == "8226");
        Assert.Contains(items, i => i.ExternalId == "8993");
        Assert.DoesNotContain(items, i => i.ExternalId == "1756"); // sempre chiuso
    }

    [Fact]
    public async Task MaxItems_caps_the_run()
    {
        Assert.Equal(2, (await Run(CsvFetcher(), """{"maxItems":2}""")).Count);
    }

    // ---- mappatura ----

    [Fact]
    public async Task Maps_real_row_field_by_field()
    {
        var items = await Run(CsvFetcher());
        var er = items.Single(i => i.ExternalId == "8227");

        Assert.StartsWith("ART-ER - Avviso per la presentazione di manifestazioni di interesse", er.Title);
        Assert.StartsWith("https://www.art-er.it/avvisi-e-gare/", er.SourceUrl);
        Assert.Equal("Regione Emilia-Romagna", er.IssuerName);
        Assert.Equal("Ente concedente", er.IssuerType);
        Assert.Equal(new DateTime(2026, 5, 25, 0, 0, 0, DateTimeKind.Utc), er.PublishedAt);
        Assert.Equal(new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc), er.Deadline);
        Assert.Equal("Emilia-Romagna", er.Location);
        Assert.Equal(Destinatario.Compagnia, er.Destinatario);
        Assert.Null(er.ApplicationUrl); // Link_piattaforma_domande vuoto nel dato: null, mai inventato
        Assert.Contains("Cos'è", er.BodyText);
        Assert.Contains("Soggetto concedente: Regione Emilia-Romagna", er.BodyText);
        Assert.Contains("Stanziamento: 23143.6 EUR", er.BodyText);
        Assert.Contains("Agevolazione concedibile: 0 - 2892 EUR", er.BodyText);
        Assert.Contains("Forma di agevolazione: Contributo/Fondo perduto", er.BodyText);
    }

    [Fact]
    public async Task Row_without_closing_date_has_null_deadline_and_multi_region_has_no_single_location()
    {
        var cultura = (await Run(CsvFetcher())).Single(i => i.ExternalId == "6121");

        Assert.Null(cultura.Deadline);
        Assert.Null(cultura.Location); // 7 regioni
        Assert.Contains("7 regioni", cultura.BodyText);
        Assert.Equal("Ministero della Cultura", cultura.IssuerName);
        Assert.Contains("Stanziamento: 142455690 EUR", cultura.BodyText);
    }

    [Fact]
    public async Task Destinatario_is_set_only_when_beneficiary_types_converge_otherwise_option_default()
    {
        var items = await Run(CsvFetcher());
        Assert.Equal(Destinatario.Compagnia, items.Single(i => i.ExternalId == "7600").Destinatario); // Impresa + Cooperative
        Assert.Null(items.Single(i => i.ExternalId == "7528").Destinatario); // Ente Pubblico + Consorzio + Università: ambiguo

        var withDefault = await Run(CsvFetcher(), """{"defaultDestinatario":"Ente"}""");
        Assert.Equal(Destinatario.Ente, withDefault.Single(i => i.ExternalId == "7528").Destinatario);
        Assert.Equal(Destinatario.Compagnia, withDefault.Single(i => i.ExternalId == "7600").Destinatario);
    }

    [Fact]
    public async Task Synthetic_rows_cover_application_url_destinatario_amounts_and_skips()
    {
        const string rows = """
            1,Bando artisti,https://example.invalid/a,2027-01-31,"ATECO 2025: 90.01; 90.03",Cultura,Toscana,Professionista,https://example.invalid/domanda
            2,Bando enti,https://example.invalid/b,2027-01-31,90.02,Cultura,Toscana,Ente Pubblico,
            3,Bando cittadini,https://example.invalid/c,2027-01-31,90.02,Cultura,Toscana,Cittadino,
            4,Senza link,,2027-01-31,90.02,Cultura,Toscana,Impresa,
            5,Link non http,ftp://example.invalid/e,2027-01-31,90.02,Cultura,Toscana,Impresa,
            6,Bando duplicato,https://example.invalid/f,2027-01-31,90.02,Cultura,Toscana,Impresa,
            6,Bando duplicato bis,https://example.invalid/g,2027-01-31,90.02,Cultura,Toscana,Impresa,
            7,Altro settore,https://example.invalid/h,2027-01-31,10.11,Turismo,Toscana,Impresa,
            8,Chiude oggi,https://example.invalid/i,2026-12-09,90.02,Cultura,Toscana,Impresa,
            9,Chiuso ieri,https://example.invalid/j,2026-12-08,90.02,Cultura,Toscana,Impresa,
            """;
        var items = await Run(InlineCsv(rows));

        Assert.Equal(new[] { "1", "2", "3", "6", "8" }, items.Select(i => i.ExternalId));
        Assert.Equal("https://example.invalid/domanda", items[0].ApplicationUrl);
        Assert.Equal(Destinatario.Artista, items[0].Destinatario);
        Assert.Equal(Destinatario.Ente, items[1].Destinatario);
        Assert.Null(items[2].Destinatario);
        Assert.Equal("Bando duplicato", items[3].Title);
        Assert.Equal(new DateTime(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc), items[4].Deadline); // la data di oggi non e' passata
    }

    [Fact]
    public async Task Blank_cells_and_scientific_amounts_are_handled()
    {
        var csv = "ID_Incentivo,Titolo,Link_istituzionale,Data_chiusura,Codici_ATECO,Settore_Attivita,Regioni,Stanziamento_incentivo,Descrizione\n"
                  + "1,Titolo,https://example.invalid/a, ,90.01,Cultura, ,5.4E7, \n";
        var item = Assert.Single(await Run(new FixturePoliteFetcher().Map(Url, FixtureResponse.Text(csv))));

        Assert.Null(item.Deadline);
        Assert.Null(item.Location);
        Assert.Contains("Stanziamento: 54000000 EUR", item.BodyText);
        Assert.DoesNotContain("Cos'è", item.BodyText);
    }

    // ---- errori di dati ----

    [Fact]
    public async Task Missing_required_column_is_a_schema_failure()
    {
        var http = new FixturePoliteFetcher().Map(Url, FixtureResponse.Text("ID,Name\n1,x\n"));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
        Assert.Contains("schema", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Rows_without_id_or_title_are_a_schema_failure()
    {
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(InlineCsv(",,https://example.invalid/a,,90.01,Cultura,,,\n")));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task Unterminated_quote_is_Parse_failure_not_a_crash()
    {
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(InlineCsv("1,\"Titolo senza chiusura,https://example.invalid/a,,90.01,Cultura,,,\n")));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"a":1}""")]
    [InlineData("""[1,2]""")]
    [InlineData("""[{"foo":"bar"}]""")]
    public async Task Malformed_json_is_Parse_failure(string body)
    {
        var http = new FixturePoliteFetcher().Map(Url, FixtureResponse.Text(body));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http, """{"format":"json"}"""));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task Empty_file_and_header_only_file_yield_nothing_without_error()
    {
        Assert.Empty(await Run(new FixturePoliteFetcher().Map(Url, FixtureResponse.Text(""))));
        Assert.Empty(await Run(InlineCsv("")));
        Assert.Empty(await Run(new FixturePoliteFetcher().Map(Url, FixtureResponse.Text("[]")), """{"format":"json"}"""));
    }

    // ---- errori di rete ----

    [Theory]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(503)]
    public async Task Http_errors_map_to_Http_failure(int status)
    {
        var http = new FixturePoliteFetcher().Map(Url, FixtureResponse.Status(status));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http));
        Assert.Equal(ConnectorFailureKind.Http, ex.Kind);
        Assert.Contains($"HTTP {status}", ex.Message);
    }

    [Fact]
    public async Task Tls_failure_from_the_fetcher_is_Tls_with_a_single_attempt()
    {
        var http = new FixturePoliteFetcher().MapRequest((_, _) => true,
            (_, _) => throw new ConnectorException(ConnectorFailureKind.Tls, "Certificato TLS non valido"));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http));

        Assert.Equal(ConnectorFailureKind.Tls, ex.Kind);
        Assert.Equal("Certificato TLS non valido", ex.Message);
        Assert.Single(http.Requests); // nessun retry, nessun URL alternativo
    }

    [Fact]
    public async Task Raw_AuthenticationException_is_mapped_to_Tls_without_retry()
    {
        var http = new FixturePoliteFetcher().MapRequest((_, _) => true,
            (_, _) => throw new AuthenticationException("The remote certificate is invalid because of errors in the certificate chain: NotTimeValid"));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http));

        Assert.Equal(ConnectorFailureKind.Tls, ex.Kind);
        Assert.IsType<AuthenticationException>(ex.InnerException);
        Assert.Single(http.Requests);
    }

    [Fact]
    public async Task Expired_certificate_through_the_real_PoliteFetcher_is_Tls_after_exactly_one_request()
    {
        // Scenario reale del 2026-12-09: www.incentivi.gov.it con certificato scaduto. Handler che lancia come farebbe SslStream.
        var handler = new ThrowingHandler(new HttpRequestException("The SSL connection could not be established.",
            new AuthenticationException("The remote certificate is invalid because of errors in the certificate chain: NotTimeValid")));
        var clock = new FixedTimeProvider();
        var options = new ScrapingOptions();
        var throttle = new HostThrottle(clock);
        var factory = new SingleHandlerFactory(handler);
        var fetcher = new PoliteFetcher(factory, new RobotsService(factory, throttle, options, clock, NullLogger<RobotsService>.Instance),
            throttle, options, clock, NullLogger.Instance,
            new ConnectorRunPolicy(IncentiviGovConnector.SourceName, RobotsPolicy.Ignore, UserAgentPolicy.Honest, null));

        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(fetcher));

        Assert.Equal(ConnectorFailureKind.Tls, ex.Kind);
        Assert.Equal("Certificato TLS non valido", ex.Message);
        Assert.Equal(1, handler.Calls);
    }

    private sealed class ThrowingHandler(Exception toThrow) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            throw toThrow;
        }
    }

    private sealed class SingleHandlerFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    // ---- options e seed ----

    [Theory]
    [InlineData("""{"format":"xml"}""")]
    [InlineData("""{"maxBytes":0}""")]
    [InlineData("""{"maxItems":0}""")]
    [InlineData("""{"maxListedSettori":0}""")]
    [InlineData("""{"atecoPrefixes":["9x"]}""")]
    [InlineData("""{"atecoPrefixes":[""]}""")]
    [InlineData("""{"settori":[" "]}""")]
    [InlineData("""{"unknown":1}""")]
    public void Invalid_options_are_rejected_with_Config_failure(string json)
    {
        var ex = Assert.Throws<ConnectorException>(() => C.ValidateOptions(json));
        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
    }

    [Fact]
    public void Seed_is_valid_and_documents_the_certificate_situation()
    {
        var s = Assert.Single(C.Seeds);
        Assert.Equal(DataSourceKind.Bando, s.Kind);
        Assert.Equal(Url, s.BaseUrl);
        Assert.StartsWith("https://", s.BaseUrl); // mai http
        Assert.Equal(10080, s.IntervalMinutes);
        Assert.Equal("CC BY 4.0", s.LicenseName);
        Assert.Equal(RobotsPolicy.Respect, s.RobotsPolicy);
        Assert.Equal(UserAgentPolicy.Honest, s.UserAgentPolicy);
        Assert.Contains("2026-12-09", s.Notes);
        Assert.Contains("scaduto", s.Notes);
        C.ValidateOptions(s.OptionsJson);
        s.ToEntity(IncentiviGovConnector.Type);
    }

    [Fact]
    public void Fixture_files_are_real_captures_with_the_documented_header()
    {
        var header = Encoding.UTF8.GetString(FixtureFiles.ReadBytes(CsvFixture)).Split('\n')[0];
        Assert.StartsWith("ID_Incentivo,idBando,Titolo,", header);
        Assert.Contains("Codici_ATECO", header);
        Assert.Contains("Settore_Attivita", header);
    }
}
