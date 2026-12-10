using System.Runtime.CompilerServices;
using System.Text;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.CkanImport;
using CastingRadar.Infrastructure.Tests.Connectors.TestKit;

namespace CastingRadar.Infrastructure.Tests.Connectors.CkanImport;

public class CkanImportConnectorTests
{
    private const string Api = "https://www.dati.gov.it/opendata/api/3/action";
    private const string PackageUrl = Api + "/package_show?id=associazioni-di-spettacolo-dal-vivo-2023-l-r-17-04";
    private const string CsvUrl =
        "https://dati.regione.umbria.it/dataset/17e93686-067b-48d6-a887-7a1cf18b74f4/resource/d8a061d4-2e95-453f-bb27-ffd7ea4d0c1e/download/opendataassociazionidispettacolo2025_opendataassociazionidispettacol.csv";

    private readonly CkanImportConnector _c = new();
    private DataSourceSeed UmbriaSeed => _c.Seeds[0];

    private static string SourcePath([CallerFilePath] string p = "") => p;
    private static string FixtureText(string name) =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(SourcePath())!, "Fixtures", name));

    private FixturePoliteFetcher Umbria() => new FixturePoliteFetcher()
        .Map(PackageUrl, FixtureResponse.Text(FixtureText("package_show_umbria.json")))
        .Map(CsvUrl, FixtureResponse.Text(FixtureText("umbria.csv")));

    private Task<List<ConnectorItem>> Run(IPoliteFetcher http, DataSourceSeed? seed = null, string? options = null) =>
        ConnectorTestContext.ToListAsync(_c.FetchAsync(
            ConnectorTestContext.Create(http, seed ?? UmbriaSeed, CkanImportConnector.Type, optionsJson: options), CancellationToken.None));

    private const string Direct = "https://example.org/data.csv";

    private FixturePoliteFetcher Csv(byte[] bytes) => new FixturePoliteFetcher().Map(Direct, FixtureResponse.Binary(bytes));

    // ---- seed + nominale su dati reali (Umbria) ----

    [Fact]
    public async Task Umbria_nominal_resolves_resource_via_ckan_and_maps_columns()
    {
        var http = Umbria();
        var leads = (await Run(http)).OfType<LeadCandidate>().ToList();

        Assert.Equal([PackageUrl, CsvUrl], http.RequestedUrls.Select(u => u.AbsoluteUri));
        Assert.Equal(6, leads.Count);
        var l = leads[0];
        Assert.Equal("A.GI.MUS ASSOCIAZIONE GIOVANILE MUSICALE", l.Denominazione);
        Assert.Equal("PERUGIA", l.Comune);
        Assert.Equal("PG", l.Provincia);
        Assert.Equal("Umbria", l.Regione);
        Assert.Equal("MUSICA PRODUZIONE", l.Tipologia);
        Assert.Equal(CsvUrl, l.SourceUrl);
        Assert.Equal("ckan:associazioni-di-spettacolo-dal-vivo-2023-l-r-17-04", l.OriginRef);
        Assert.Null(l.CodiceFiscale);
        Assert.Null(l.Website);
        Assert.Null(l.Signals);
    }

    [Fact]
    public async Task First_csv_resource_wins_over_old_versions()
    {
        var http = Umbria();
        await Run(http);
        Assert.DoesNotContain(http.RequestedUrls, u => u.AbsoluteUri.Contains("57b089dd"));
    }

    [Fact]
    public async Task Resource_name_filter_picks_matching_resource()
    {
        var other = "https://dati.regione.umbria.it/dataset/17e93686-067b-48d6-a887-7a1cf18b74f4/resource/0e9a7b46-ec81-42c5-ad3b-17ecdf7e1bda/download/associazioni-di-spettacolo-dal-vivo-l.r.-17-2024-nuovo_cleaned.csv";
        var http = Umbria().Map(other, FixtureResponse.Text(FixtureText("umbria.csv")));
        var opts = UmbriaSeed.OptionsJson!.Replace("\"resourceFormat\":\"CSV\"", "\"resourceFormat\":\"CSV\",\"resourceName\":\"2024\"");
        await Run(http, options: opts);
        Assert.Contains(http.RequestedUrls, u => u.AbsoluteUri == other);
    }

    // ---- codifiche e separatori ----

    [Fact]
    public async Task Windows1252_file_is_decoded_with_accents()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var bytes = Encoding.GetEncoding(1252).GetBytes("NOME;COMUNE\r\nTeatro dell'Opera «Città»;Perugia\r\nCompagnia Più;Forlì\r\n");
        var opts = """{"resourceUrl":"https://example.org/data.csv","columnMap":{"denominazione":"NOME","comune":"COMUNE"}}""";
        var leads = (await Run(Csv(bytes), options: opts)).OfType<LeadCandidate>().ToList();
        Assert.Equal(["Teatro dell'Opera «Città»", "Compagnia Più"], leads.Select(x => x.Denominazione));
        Assert.Equal("Forlì", leads[1].Comune);
    }

    [Fact]
    public async Task Explicit_latin1_encoding_option()
    {
        var bytes = Encoding.Latin1.GetBytes("NOME\nCompagnia Più\n");
        var opts = """{"resourceUrl":"https://example.org/data.csv","encoding":"iso-8859-1","separator":";","columnMap":{"denominazione":"NOME"}}""";
        var leads = (await Run(Csv(bytes), options: opts)).OfType<LeadCandidate>().ToList();
        Assert.Equal("Compagnia Più", Assert.Single(leads).Denominazione);
    }

    [Fact]
    public async Task Utf8_with_bom_is_decoded_and_header_bom_stripped()
    {
        var bytes = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes("NOME;COMUNE\nÈ Teatro;Pisa\n")).ToArray();
        var opts = """{"resourceUrl":"https://example.org/data.csv","columnMap":{"denominazione":"NOME","comune":"COMUNE"}}""";
        var l = Assert.Single((await Run(Csv(bytes), options: opts)).OfType<LeadCandidate>());
        Assert.Equal("È Teatro", l.Denominazione);
    }

    [Theory]
    [InlineData("NOME,COMUNE\nTeatro A,Pisa\n")]
    [InlineData("NOME\tCOMUNE\nTeatro A\tPisa\n")]
    [InlineData("NOME|COMUNE\nTeatro A|Pisa\n")]
    public async Task Separator_is_auto_detected(string csv)
    {
        var opts = """{"resourceUrl":"https://example.org/data.csv","columnMap":{"denominazione":"NOME","comune":"COMUNE"}}""";
        var l = Assert.Single((await Run(Csv(Encoding.UTF8.GetBytes(csv)), options: opts)).OfType<LeadCandidate>());
        Assert.Equal("Pisa", l.Comune);
    }

    // ---- mappatura, filtri, assenza di dati ----

    [Fact]
    public async Task Full_column_map_and_defaults()
    {
        var csv = "NOME;CF;CITTA;PR;REG;TIPO;WEB\nTeatro Verdi;01234567890;Pisa;pi;;Teatro;www.teatroverdi.example\nSala B;;Lucca;LU;Lombardia;;non un sito\n";
        var opts = """
            {"resourceUrl":"https://example.org/data.csv","defaultRegione":"Toscana","defaultTipologia":"Luogo",
             "columnMap":{"denominazione":"NOME","codiceFiscale":"CF","comune":"CITTA","provincia":"PR","regione":"REG","tipologia":"TIPO","sito":"WEB"}}
            """;
        var leads = (await Run(Csv(Encoding.UTF8.GetBytes(csv)), options: opts)).OfType<LeadCandidate>().ToList();

        Assert.Equal("01234567890", leads[0].CodiceFiscale);
        Assert.Equal("Toscana", leads[0].Regione);           // default
        Assert.Equal("Teatro", leads[0].Tipologia);
        Assert.Equal("https://www.teatroverdi.example/", leads[0].Website);
        Assert.Null(leads[1].CodiceFiscale);                  // cella vuota = null
        Assert.Equal("Lombardia", leads[1].Regione);          // colonna vince sul default
        Assert.Equal("Luogo", leads[1].Tipologia);            // default
        Assert.Null(leads[1].Website);                        // "non un sito" non e' un URL
    }

    [Fact]
    public async Task Natural_person_codice_fiscale_is_discarded_unless_allowed()
    {
        var csv = "NOME;CF\nMario Rossi;RSSMRA80A01H501U\nTeatro Verdi;01234567890\n";
        var opts = """{"resourceUrl":"https://example.org/data.csv","columnMap":{"denominazione":"NOME","codiceFiscale":"CF"}}""";
        var names = (await Run(Csv(Encoding.UTF8.GetBytes(csv)), options: opts)).OfType<LeadCandidate>().Select(l => l.Denominazione);
        Assert.Equal(["Teatro Verdi"], names);

        var all = (await Run(Csv(Encoding.UTF8.GetBytes(csv)),
            options: opts.Replace("\"columnMap\"", "\"allowNaturalPersons\":true,\"columnMap\""))).OfType<LeadCandidate>().Count();
        Assert.Equal(2, all);
    }

    [Fact]
    public async Task Rows_without_name_are_skipped_and_max_rows_caps()
    {
        var csv = "NOME\nA\n\n;\nB\nC\n";
        var opts = """{"resourceUrl":"https://example.org/data.csv","maxRows":3,"columnMap":{"denominazione":"NOME"}}""";
        var names = (await Run(Csv(Encoding.UTF8.GetBytes(csv)), options: opts)).OfType<LeadCandidate>().Select(l => l.Denominazione);
        Assert.Equal(["A", "B"], names); // maxRows conta le righe dati lette (A, riga ";", B), non le lead
    }

    [Fact]
    public async Task Header_only_or_empty_file_yields_nothing()
    {
        var opts = """{"resourceUrl":"https://example.org/data.csv","columnMap":{"denominazione":"NOME"}}""";
        Assert.Empty(await Run(Csv(Encoding.UTF8.GetBytes("NOME;COMUNE\n")), options: opts));
        Assert.Empty(await Run(Csv([]), options: opts));
    }

    // ---- errori ----

    [Fact]
    public async Task Missing_mapped_column_is_parse_error()
    {
        var opts = """{"resourceUrl":"https://example.org/data.csv","columnMap":{"denominazione":"RAGIONE_SOCIALE"}}""";
        var ex = await Assert.ThrowsAsync<ConnectorException>(() =>
            Run(Csv(Encoding.UTF8.GetBytes("NOME;COMUNE\nA;B\n")), options: opts));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
        Assert.Contains("RAGIONE_SOCIALE", ex.Message);
    }

    [Fact]
    public async Task Html_instead_of_csv_is_parse_error_not_crash()
    {
        var opts = """{"resourceUrl":"https://example.org/data.csv","columnMap":{"denominazione":"NOME"}}""";
        var ex = await Assert.ThrowsAsync<ConnectorException>(() =>
            Run(Csv(Encoding.UTF8.GetBytes("<!DOCTYPE html><html><body>Errore</body></html>")), options: opts));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task Unclosed_quote_is_parse_error()
    {
        var opts = """{"resourceUrl":"https://example.org/data.csv","separator":";","columnMap":{"denominazione":"NOME"}}""";
        var ex = await Assert.ThrowsAsync<ConnectorException>(() =>
            Run(Csv(Encoding.UTF8.GetBytes("NOME\n\"aperta;x\n")), options: opts));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Theory]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(503)]
    public async Task Dead_resource_is_http_error_not_crash(int status)
    {
        var http = new FixturePoliteFetcher().Map(Direct, FixtureResponse.Status(status));
        var opts = """{"resourceUrl":"https://example.org/data.csv","columnMap":{"denominazione":"NOME"}}""";
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http, options: opts));
        Assert.Equal(ConnectorFailureKind.Http, ex.Kind);
        Assert.Contains(status.ToString(), ex.Message);
    }

    [Fact]
    public async Task Dataset_without_matching_format_is_http_error()
    {
        var pkg = """{"success":true,"result":{"id":"1","name":"d","resources":[{"id":"r","name":"x","format":"PDF","url":"https://example.org/x.pdf"}]}}""";
        var http = new FixturePoliteFetcher().Map(Api + "/package_show?id=d", FixtureResponse.Text(pkg));
        var opts = $$$"""{"apiBase":"{{{Api}}}","datasetId":"d","columnMap":{"denominazione":"NOME"}}""";
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http, options: opts));
        Assert.Equal(ConnectorFailureKind.Http, ex.Kind);
    }

    [Fact]
    public async Task Malformed_catalog_json_is_parse_error()
    {
        var http = new FixturePoliteFetcher().Map(PackageUrl, FixtureResponse.Text("<html>non json"));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task Disabled_toscana_seed_fails_cleanly_when_run_manually_on_404()
    {
        var toscana = _c.Seeds.Single(s => s.Name.Contains("rt-luoghispett"));
        var pkg = """{"success":true,"result":{"id":"1","name":"regione-toscana-i-luoghi-dello-spettacolo","resources":[{"id":"r","name":"I luoghi dello spettacolo","format":"CSV","url":"http://servizi.toscana.it/RT/mappe/LuoghiAllxOD.csv"}]}}""";
        var http = new FixturePoliteFetcher()
            .Map(Api + "/package_show?id=regione-toscana-i-luoghi-dello-spettacolo", FixtureResponse.Text(pkg))
            .Map("http://servizi.toscana.it/RT/mappe/LuoghiAllxOD.csv", FixtureResponse.Status(404));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(http, toscana));
        Assert.Equal(ConnectorFailureKind.Http, ex.Kind);
        Assert.Contains("404", ex.Message);
    }

    // ---- options e seed ----

    [Theory]
    [InlineData("""{"columnMap":{"denominazione":"A"}}""")]                                       // niente apiBase/datasetId/resourceUrl
    [InlineData("""{"apiBase":"ftp://x","datasetId":"d","columnMap":{"denominazione":"A"}}""")]
    [InlineData("""{"resourceUrl":"https://x.org/a.csv"}""")]                                      // columnMap mancante
    [InlineData("""{"resourceUrl":"https://x.org/a.csv","separator":"ab","columnMap":{"denominazione":"A"}}""")]
    [InlineData("""{"resourceUrl":"https://x.org/a.csv","encoding":"ebcdic","columnMap":{"denominazione":"A"}}""")]
    [InlineData("""{"resourceUrl":"https://x.org/a.csv","maxRows":0,"columnMap":{"denominazione":"A"}}""")]
    [InlineData("""{"resourceUrl":"https://x.org/a.csv","nuovo":1,"columnMap":{"denominazione":"A"}}""")]
    public void Invalid_options_are_config_errors(string json)
    {
        var ex = Assert.Throws<ConnectorException>(() => _c.ValidateOptions(json));
        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
    }

    [Fact]
    public void Seeds_are_manual_complete_and_options_valid()
    {
        Assert.Equal(3, _c.Seeds.Count);
        Assert.Equal(_c.Seeds.Count, _c.Seeds.Select(s => s.Name).Distinct().Count());
        foreach (var s in _c.Seeds)
        {
            _c.ValidateOptions(s.OptionsJson);
            Assert.Equal(ScheduleMode.Manual, s.ScheduleMode);   // Q10: mai schedulata
            Assert.Null(s.IntervalMinutes);
            Assert.Equal(DataSourceKind.Lead, s.Kind);
            Assert.Equal(RobotsPolicy.Respect, s.RobotsPolicy);
            Assert.Equal(UserAgentPolicy.Honest, s.UserAgentPolicy);
            Assert.Contains("2026-12-09", s.Notes);
            Assert.False(string.IsNullOrWhiteSpace(s.LicenseNotes));
        }
    }

    [Fact]
    public void Dead_or_unverified_sources_are_seeded_disabled_with_a_note()
    {
        var disabled = _c.Seeds.Where(s => !s.IsEnabled).ToList();
        Assert.Equal(2, disabled.Count);
        Assert.All(disabled, s => Assert.StartsWith("DISABILITATA", s.Notes));
        Assert.Contains(disabled, s => s.Name.Contains("rt-luoghispett") && s.Notes!.Contains("404"));
        Assert.True(_c.Seeds[0].IsEnabled);
    }

    // ---- idempotenza ----

    [Fact]
    public async Task Idempotent_second_run_creates_nothing_new()
    {
        var sink = new InMemoryLeadSink();
        async Task<List<LeadOutcome>> RunOnce()
        {
            var subs = (await Run(Umbria())).OfType<LeadCandidate>()
                .Select(l => new LeadSubmission(l, new LeadProvenance(1, "ckan", l.SourceUrl, DateTime.UtcNow, Reliability.DaVerificare, null, null)))
                .ToList();
            return (await sink.UpsertManyAsync(subs)).Select(r => r.Outcome).ToList();
        }
        var first = await RunOnce();
        var second = await RunOnce();
        Assert.Equal(6, first.Count(o => o == LeadOutcome.Created));
        Assert.DoesNotContain(LeadOutcome.Created, second);
    }
}
