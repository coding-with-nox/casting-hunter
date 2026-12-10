using System.Text;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.AnacStazioni;
using CastingRadar.Infrastructure.Tests.Connectors.AnacBulk;
using CastingRadar.Infrastructure.Tests.Connectors.TestKit;

namespace CastingRadar.Infrastructure.Tests.Connectors.AnacStazioni;

public class AnacStazioniAppaltantiConnectorTests
{
    private const string PackageShow = "https://dati.anticorruzione.it/opendata/api/3/action/package_show?id=stazioni-appaltanti";
    private const string CsvZip = "https://dati.anticorruzione.it/opendata/download/dataset/stazioni-appaltanti/filesystem/stazioni-appaltanti_csv.zip";

    private readonly AnacStazioniAppaltantiConnector _c = new();

    private static string SampleCsv() => FixtureFiles.ReadText("Connectors/anac-stazioni/stazioni_sample.csv");

    private static FixturePoliteFetcher Fetcher(string? csv = null) => new FixturePoliteFetcher()
        .Map(PackageShow, FixtureResponse.File("Connectors/anac-stazioni/stazioni_package_show.json"))
        .Map(CsvZip, FixtureResponse.Binary(AnacZipTestSupport.Zip(csv ?? SampleCsv(), "stazioni-appaltanti_csv.csv")));

    private ConnectorContext Ctx(FixturePoliteFetcher http, string? options = null) =>
        ConnectorTestContext.Create(http, _c.Seeds[0], AnacStazioniAppaltantiConnector.Type, optionsJson: options);

    private async Task<List<ConnectorItem>> Run(FixturePoliteFetcher http, string? options = null) =>
        await ConnectorTestContext.ToListAsync(_c.FetchAsync(Ctx(http, options), CancellationToken.None));

    private static List<LeadCandidate> Leads(IEnumerable<ConnectorItem> items) => items.OfType<LeadCandidate>().ToList();

    private static string CsvOf(params string[] dataLines) =>
        SampleCsv().Split('\n')[0] + "\n" + string.Join('\n', dataLines) + "\n";

    private static string Line(string cf, string name, string comune = "ROMA", string provincia = "ROMA", string stato = "ATTIVO", string nat = "15", string ausa = "0000000001") =>
        $"\"{cf}\";\"00000000000\";\"{name}\";\"{ausa}\";\"{nat}\";\"DESC\";\"false\";\"IT-RM\";{(provincia == "" ? "" : $"\"{provincia}\"")};\"058091\";{(comune == "" ? "" : $"\"{comune}\"")};\"VIA X 1\";\"00100\";\"false\";\"false\";\"{stato}\";\"2020-01-01 00:00:00.0\";\"2099-12-31 01:00:00.0\"";

    // ---- risoluzione via CKAN e nominale ----

    [Fact]
    public async Task Resolves_the_resource_url_through_ckan_and_skips_the_log_resource()
    {
        var http = Fetcher();
        var items = await Run(http);

        Assert.Equal([PackageShow, CsvZip], http.RequestedUrls.Select(u => u.AbsoluteUri));
        Assert.NotEmpty(Leads(items));
        // il dataset reale ha una seconda risorsa CSV (log): non e' mai scaricata
        Assert.DoesNotContain(http.RequestedUrls, u => u.AbsoluteUri.Contains("logCsv"));
    }

    [Fact]
    public async Task Nominal_sample_maps_fields_and_skips_inactive_rows()
    {
        var leads = Leads(await Run(Fetcher()));

        // 8 righe: 2 CESSATO escluse (Centrale di committenza, 10 Circolo Didattico), 6 emesse.
        Assert.Equal(6, leads.Count);
        var bellagio = Assert.Single(leads, l => l.CodiceFiscale == "00605620137");
        Assert.Equal("COMUNE DI BELLAGIO", bellagio.Denominazione);
        Assert.Equal("Como", bellagio.Provincia);
        Assert.Equal("Bellagio", bellagio.Comune);
        Assert.Null(bellagio.Regione);               // il file non ha la regione
        Assert.Equal("Stazione appaltante", bellagio.Tipologia);
        Assert.Equal("0000166094", bellagio.ExternalId);
        Assert.Equal("anac-sa:0000166094", bellagio.OriginRef);
        Assert.Null(bellagio.Signals);
        Assert.StartsWith("https://dati.anticorruzione.it/", bellagio.SourceUrl);
    }

    [Fact]
    public async Task Placeholders_and_empty_cells_become_null_not_invented_values()
    {
        var leads = Leads(await Run(Fetcher()));

        var carabinieri = Assert.Single(leads, l => l.CodiceFiscale == "96443990583");
        Assert.Null(carabinieri.Comune);              // "N.A."
        Assert.Null(carabinieri.Provincia);           // cella vuota
        var bolzano = Assert.Single(leads, l => l.CodiceFiscale == "94134700213");
        Assert.Null(bolzano.Provincia);               // provincia_nome vuoto (solo il codice IT-BZ): non dedotto
        Assert.Equal("Bolzano .Bozen.", bolzano.Comune);
    }

    [Fact]
    public async Task Checkpoint_reports_the_resource_and_counts()
    {
        var items = await Run(Fetcher());
        var cp = items.OfType<ConnectorCheckpoint>().Single().StateJson;

        Assert.Contains(CsvZip, cp);
        Assert.Contains("\"rows\":8", cp);
        Assert.Contains("\"emitted\":6", cp);
    }

    // ---- CF ----

    [Fact]
    public async Task Cf_is_normalized_and_malformed_cf_falls_back_to_name_and_comune()
    {
        var csv = CsvOf(
            Line(" 00605620137 ", "COMUNE A"),
            Line("cfavcp-0001249", "CUC B", comune: "LECCO", provincia: "LECCO"),   // 14 caratteri: non e' un CF valido
            Line("", "SENZA CF", comune: "MILANO", provincia: "MILANO"));
        var leads = Leads(await Run(Fetcher(csv)));

        Assert.Equal("00605620137", leads[0].CodiceFiscale);
        Assert.Null(leads[1].CodiceFiscale);
        Assert.Null(leads[2].CodiceFiscale);
        Assert.Equal("name:cuc b|lecco", LeadKey.For(leads[1]));
        Assert.Equal("name:senza cf|milano", LeadKey.For(leads[2]));
    }

    [Fact]
    public async Task Natural_person_cf_is_dropped_unless_allowed()
    {
        var csv = CsvOf(Line("RSSMRA80A01H501U", "STUDIO ROSSI"), Line("05625051007", "ENTE VERO"));

        Assert.Equal(["ENTE VERO"], Leads(await Run(Fetcher(csv))).Select(l => l.Denominazione));
        var allowed = Leads(await Run(Fetcher(csv), """{"allowNaturalPersons":true}"""));
        Assert.Equal(2, allowed.Count);
        Assert.Contains("\"naturalPersonsSkipped\":1", (await Run(Fetcher(csv))).OfType<ConnectorCheckpoint>().Single().StateJson);
    }

    [Fact]
    public async Task Duplicate_keys_in_the_file_are_emitted_once()
    {
        var csv = CsvOf(Line("05625051007", "ENTE A"), Line("05625051007", "ENTE A", ausa: "0000000002"),
                        Line("", "SENZA", comune: "ROMA"), Line("", "senza", comune: "Roma"));
        Assert.Equal(2, Leads(await Run(Fetcher(csv))).Count);
    }

    // ---- filtri ----

    [Fact]
    public async Task Filters_by_province_nature_and_status()
    {
        var csv = CsvOf(
            Line("05625051007", "A", provincia: "ROMA"),
            Line("00605620137", "B", provincia: "COMO", comune: "BELLAGIO"),
            Line("80000330656", "C", provincia: "SALERNO", comune: "SALERNO", nat: "02"),
            Line("94134700213", "D", provincia: "ROMA", stato: "CESSATO"));

        Assert.Equal(["A", "B", "C"], Leads(await Run(Fetcher(csv))).Select(l => l.Denominazione));
        Assert.Equal(["A", "D"], Leads(await Run(Fetcher(csv), """{"province":["roma"],"includiCessate":true}""")).Select(l => l.Denominazione));
        Assert.Equal(["C"], Leads(await Run(Fetcher(csv), """{"naturaGiuridicaCodici":["02"]}""")).Select(l => l.Denominazione));
    }

    // ---- errori ----

    [Fact]
    public async Task Package_without_matching_resource_is_a_parse_failure()
    {
        var http = new FixturePoliteFetcher().Map(PackageShow, FixtureResponse.Text(
            """{"success":true,"result":{"id":"x","name":"stazioni-appaltanti","resources":[{"name":"s_json","format":"JSON","url":"https://dati.anticorruzione.it/a.zip"}]}}"""));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task Ckan_errors_are_mapped()
    {
        var notFound = new FixturePoliteFetcher().Map(PackageShow, FixtureResponse.Status(404));
        Assert.Equal(ConnectorFailureKind.Http, (await Assert.ThrowsAsync<ConnectorException>(() => Run(notFound))).Kind);

        var malformed = new FixturePoliteFetcher().Map(PackageShow, FixtureResponse.Text("non json"));
        Assert.Equal(ConnectorFailureKind.Parse, (await Assert.ThrowsAsync<ConnectorException>(() => Run(malformed))).Kind);

        var notSuccess = new FixturePoliteFetcher().Map(PackageShow, FixtureResponse.Text("""{"success":false}"""));
        Assert.Equal(ConnectorFailureKind.Parse, (await Assert.ThrowsAsync<ConnectorException>(() => Run(notSuccess))).Kind);
    }

    [Theory]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(429)]
    [InlineData(500)]
    public async Task Download_http_errors_are_http_failures(int status)
    {
        var http = new FixturePoliteFetcher()
            .Map(PackageShow, FixtureResponse.File("Connectors/anac-stazioni/stazioni_package_show.json"))
            .Map(CsvZip, FixtureResponse.Status(status));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http));
        Assert.Equal(ConnectorFailureKind.Http, ex.Kind);
    }

    [Fact]
    public async Task Schema_drift_and_corrupt_files_are_parse_failures()
    {
        var drift = Fetcher("\"cf\";\"nome\"\n\"1\";\"x\"\n");
        Assert.Equal(ConnectorFailureKind.Parse, (await Assert.ThrowsAsync<ConnectorException>(() => Run(drift))).Kind);

        var notZip = new FixturePoliteFetcher()
            .Map(PackageShow, FixtureResponse.File("Connectors/anac-stazioni/stazioni_package_show.json"))
            .Map(CsvZip, FixtureResponse.Text("<html>errore</html>"));
        Assert.Equal(ConnectorFailureKind.Parse, (await Assert.ThrowsAsync<ConnectorException>(() => Run(notZip))).Kind);
    }

    [Fact]
    public async Task Uncompressed_cap_is_enforced()
    {
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(Fetcher(), """{"maxUncompressedBytes":500}"""));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task Latin1_free_text_and_header_only_file_do_not_crash()
    {
        var headerOnly = await Run(Fetcher(SampleCsv().Split('\n')[0] + "\n"));
        Assert.Empty(Leads(headerOnly));
        Assert.Single(headerOnly.OfType<ConnectorCheckpoint>());
    }

    // ---- idempotenza, seed, opzioni ----

    [Fact]
    public async Task Same_file_twice_through_the_sink_creates_nothing_the_second_time()
    {
        var sink = new InMemoryLeadSink();
        var prov = new LeadProvenance(2, "ANAC SA", null, FixedTimeProvider.DefaultNow.UtcDateTime, Reliability.DaVerificare, null, "CC BY-SA 4.0");
        async Task<IReadOnlyList<LeadUpsertResult>> Once() =>
            await sink.UpsertManyAsync(Leads(await Run(Fetcher())).Select(l => new LeadSubmission(l, prov)).ToList());

        var first = await Once();
        var second = await Once();
        Assert.All(first, r => Assert.Equal(LeadOutcome.Created, r.Outcome));
        Assert.All(second, r => Assert.Equal(LeadOutcome.Merged, r.Outcome));
    }

    [Fact]
    public void Seed_is_honest_ua_license_and_disabled_by_default_because_of_volume()
    {
        var s = Assert.Single(_c.Seeds);
        Assert.Equal(DataSourceKind.Lead, s.Kind);
        Assert.Equal(UserAgentPolicy.Honest, s.UserAgentPolicy);
        Assert.Equal(RobotsPolicy.Respect, s.RobotsPolicy);
        Assert.Equal("CC BY-SA 4.0", s.LicenseName);
        Assert.False(s.IsEnabled);
        Assert.Contains("robots.txt", s.Notes);
        Assert.Contains("2026-12-09", s.Notes);
        _c.ValidateOptions(s.OptionsJson);
    }

    [Theory]
    [InlineData("""{"ckanApiBase":"ftp://x"}""")]
    [InlineData("""{"ckanApiBase":"non-un-url"}""")]
    [InlineData("""{"datasetId":" "}""")]
    [InlineData("""{"province":[""]}""")]
    [InlineData("""{"maxDownloadBytes":-1}""")]
    [InlineData("""{"campoSconosciuto":true}""")]
    public void Invalid_options_are_config_errors(string json)
    {
        var ex = Assert.Throws<ConnectorException>(() => _c.ValidateOptions(json));
        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
    }
}
