using System.Text;
using System.Text.Json;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.AnacBulk;
using CastingRadar.Infrastructure.Tests.Connectors.TestKit;

namespace CastingRadar.Infrastructure.Tests.Connectors.AnacBulk;

public class AnacBulkCigConnectorTests
{
    private const string Jan2025 = "https://dati.anticorruzione.it/opendata/download/dataset/cig-2025/filesystem/cig_csv_2025_01.zip";
    private const string Feb2025 = "https://dati.anticorruzione.it/opendata/download/dataset/cig-2025/filesystem/cig_csv_2025_02.zip";
    private const string Mar2025 = "https://dati.anticorruzione.it/opendata/download/dataset/cig-2025/filesystem/cig_csv_2025_03.zip";

    private readonly AnacBulkCigConnector _c = new();

    // Orologio: 10 febbraio 2025 => ultimo mese pubblicabile = 2025-01.
    private static readonly DateTimeOffset Feb10 = new(2025, 2, 10, 9, 0, 0, TimeSpan.Zero);

    private static string SampleCsv() => FixtureFiles.ReadText("Connectors/anac-bulk/cig_sample.csv");

    private static FixturePoliteFetcher JanFetcher(string? csv = null) =>
        new FixturePoliteFetcher().Map(Jan2025, FixtureResponse.Binary(AnacZipTestSupport.Zip(csv ?? SampleCsv())));

    private ConnectorContext Ctx(FixturePoliteFetcher http, string? options = null, DateTimeOffset? now = null, string? state = null) =>
        ConnectorTestContext.Create(http, _c.Seeds[0], AnacBulkCigConnector.Type, new FixedTimeProvider(now ?? Feb10),
            stateJson: state, optionsJson: options ?? """{"initialLookbackMonths":1}""");

    private async Task<List<ConnectorItem>> Run(ConnectorContext ctx) =>
        await ConnectorTestContext.ToListAsync(_c.FetchAsync(ctx, CancellationToken.None));

    private static List<LeadCandidate> Leads(IEnumerable<ConnectorItem> items) => items.OfType<LeadCandidate>().ToList();

    private static JsonElement LastState(IEnumerable<ConnectorItem> items) =>
        JsonDocument.Parse(items.OfType<ConnectorCheckpoint>().Last().StateJson).RootElement;

    /// <summary>Header reale + righe sintetiche (valori vuoti per le colonne non indicate).</summary>
    private static string CsvOf(params Dictionary<string, string>[] rows)
    {
        var header = SampleCsv().Split('\n')[0].TrimEnd('\r');
        var cols = header.Split(';').Select(c => c.Trim('"')).ToArray();
        var sb = new StringBuilder(header).Append('\n');
        foreach (var r in rows)
            sb.AppendJoin(';', cols.Select(c => r.TryGetValue(c, out var v) ? "\"" + v.Replace("\"", "\"\"") + "\"" : "")).Append('\n');
        return sb.ToString();
    }

    private static Dictionary<string, string> Row(string cig, string cpv, string cf, string name, string oggetto = "SPETTACOLO") => new()
    {
        ["cig"] = cig, ["cod_cpv"] = cpv, ["cf_amministrazione_appaltante"] = cf,
        ["denominazione_amministrazione_appaltante"] = name, ["oggetto_gara"] = oggetto,
        ["importo_lotto"] = "1000.5", ["data_pubblicazione"] = "2025-01-15", ["sezione_regionale"] = "SEZIONE REGIONALE LAZIO",
    };

    // ---- nominale, aggregazione, mappatura ----

    [Fact]
    public async Task Nominal_month_filters_by_cpv_and_aggregates_by_ente()
    {
        var http = JanFetcher();
        var items = await Run(Ctx(http));

        var leads = Leads(items);
        Assert.Equal(6, leads.Count);
        Assert.DoesNotContain(leads, l => l.Denominazione.Contains("GALLICANO") || l.Denominazione.Contains("CAGLIARI") || l.Denominazione.Contains("INF-ACT"));
        Assert.Equal(Jan2025, Assert.Single(http.RequestedUrls).AbsoluteUri);

        var state = LastState(items);
        Assert.Equal("2025-01", state.GetProperty("lastMonth").GetString());
        Assert.Equal("cig_csv_2025_01.zip", state.GetProperty("lastFile").GetString());
        Assert.Equal(14, state.GetProperty("rows").GetInt64());
        Assert.Equal(10, state.GetProperty("matched").GetInt64());
        Assert.Equal(6, state.GetProperty("leads").GetInt32());
    }

    [Fact]
    public async Task Ente_with_several_rows_gets_one_signal_per_cig_and_mapped_fields()
    {
        var leads = Leads(await Run(Ctx(JanFetcher())));
        var salerno = Assert.Single(leads, l => l.CodiceFiscale == "80000330656");

        Assert.Equal("COMUNE DI SALERNO", salerno.Denominazione);
        Assert.Equal("Campania", salerno.Regione);
        Assert.Null(salerno.Comune);      // la sede non e' nel file: mai dedotta
        Assert.Null(salerno.Provincia);
        Assert.Equal("Stazione appaltante", salerno.Tipologia);
        Assert.Equal("anac-bulk:2025-01", salerno.OriginRef);
        Assert.Equal("https://dati.anticorruzione.it/opendata/dataset/cig-2025", salerno.SourceUrl);

        // 3 CIG distinti (la riga duplicata e quella con CPV diverso ma stesso CIG non generano segnali in piu').
        Assert.Equal(3, salerno.Signals!.Count);
        Assert.Equal(["B4C1451F02", "B4F2CDE79E", "B50C372C72"], salerno.Signals.Select(s => s.Reference!).Order().ToArray());
        var s1 = salerno.Signals.Single(s => s.Reference == "B50C372C72");
        Assert.Equal("GaraSpettacolo", s1.Type);
        Assert.Equal(new DateTime(2025, 1, 27, 0, 0, 0, DateTimeKind.Utc), s1.Date);
        Assert.Contains("importo 31200 EUR", s1.Description);
        Assert.Contains("CPV 92312000", s1.Description);
    }

    [Fact]
    public async Task Cpv_without_check_digit_matches_and_central_section_has_no_region()
    {
        var leads = Leads(await Run(Ctx(JanFetcher())));

        Assert.Contains(leads, l => l.Denominazione == "COMUNE DI VALLARSA");       // cod_cpv "79952000" senza cifra di controllo
        var poste = Assert.Single(leads, l => l.Denominazione == "POSTE ITALIANE SPA");
        Assert.Null(poste.Regione);                                                   // "SEZIONE REGIONALE CENTRALE" = ente nazionale
        Assert.Equal("Lazio", Assert.Single(leads, l => l.CodiceFiscale == "05625051007").Regione);
    }

    // ---- filtri in streaming ----

    [Fact]
    public async Task Region_and_province_filters_apply()
    {
        var byRegion = Leads(await Run(Ctx(JanFetcher(), """{"initialLookbackMonths":1,"sezioniRegionali":["campania"]}""")));
        Assert.Equal(["COMUNE DI SALERNO"], byRegion.Select(l => l.Denominazione));

        var byProvince = Leads(await Run(Ctx(JanFetcher(), """{"initialLookbackMonths":1,"province":["venezia"]}""")));
        Assert.Equal(["VE.LA SPA"], byProvince.Select(l => l.Denominazione));
    }

    [Fact]
    public async Task Cpv_option_supports_exact_and_prefix_codes()
    {
        var exact = Leads(await Run(Ctx(JanFetcher(), """{"initialLookbackMonths":1,"cpv":["79952000"]}""")));
        Assert.Equal(["COMUNE DI SALERNO", "COMUNE DI VALLARSA", "POSTE ITALIANE SPA", "VE.LA SPA", "ZETEMA PROGETTO CULTURA SRL"],
            exact.Select(l => l.Denominazione).Order().ToArray());

        var prefix = Leads(await Run(Ctx(JanFetcher(), """{"initialLookbackMonths":1,"cpv":["923*"]}""")));
        Assert.Equal(["COMUNE DI SALERNO", "FONDAZIONE NAZIONALE DELLA DANZA"], prefix.Select(l => l.Denominazione).Order().ToArray());
    }

    [Fact]
    public async Task Signals_per_ente_are_capped_keeping_the_most_recent()
    {
        var rows = Enumerable.Range(1, 5).Select(i =>
        {
            var r = Row($"CIG{i:000}", "92312000-1", "01234567890", "COMUNE DI ESEMPIO");
            r["data_pubblicazione"] = $"2025-01-{i:00}";
            return r;
        }).ToArray();
        var leads = Leads(await Run(Ctx(JanFetcher(CsvOf(rows)), """{"initialLookbackMonths":1,"maxSignalsPerEnte":2}""")));

        var signals = Assert.Single(leads).Signals!;
        Assert.Equal(["CIG005", "CIG004"], signals.Select(s => s.Reference!).ToArray());
    }

    [Fact]
    public async Task Quoted_fields_with_separator_quotes_and_newlines_are_parsed()
    {
        var csv = CsvOf(Row("CIGQ1", "79952000-2", "01234567890", "TEATRO \"ALFA\"; SPA", "SERATA; \"GALA\"\nSECONDA RIGA"));
        var leads = Leads(await Run(Ctx(JanFetcher(csv))));

        var lead = Assert.Single(leads);
        Assert.Equal("TEATRO \"ALFA\"; SPA", lead.Denominazione);
        Assert.Contains("SERATA; \"GALA\" SECONDA RIGA", lead.Signals![0].Description);
    }

    // ---- persone fisiche (Q9) e CF ----

    [Fact]
    public async Task Natural_person_cf_is_dropped_unless_allowed()
    {
        var csv = CsvOf(
            Row("CIGP1", "92312000-1", "RSSMRA80A01H501U", "MARIO ROSSI"),
            Row("CIGP2", "92312000-1", "05625051007", "ENTE VERO"));

        var dropped = await Run(Ctx(JanFetcher(csv)));
        Assert.Equal(["ENTE VERO"], Leads(dropped).Select(l => l.Denominazione));
        Assert.Equal(1, LastState(dropped).GetProperty("naturalPersonsSkipped").GetInt32());

        var allowed = Leads(await Run(Ctx(JanFetcher(csv), """{"initialLookbackMonths":1,"allowNaturalPersons":true}""")));
        Assert.Contains(allowed, l => l.CodiceFiscale == "RSSMRA80A01H501U");
    }

    [Fact]
    public async Task Row_without_cf_is_kept_with_null_cf_and_aggregated_by_name()
    {
        var csv = CsvOf(
            Row("CIGN1", "92312000-1", "", "Associazione  Culturale X"),
            Row("CIGN2", "92312000-1", "", "ASSOCIAZIONE CULTURALE x"));
        var lead = Assert.Single(Leads(await Run(Ctx(JanFetcher(csv)))));

        Assert.Null(lead.CodiceFiscale);
        Assert.Equal("Associazione Culturale X", lead.Denominazione);
        Assert.Equal(2, lead.Signals!.Count);
    }

    // ---- mese non pubblicato, checkpoint, arretrato ----

    [Fact]
    public async Task Missing_month_404_is_success_with_note_and_no_items()
    {
        var http = new FixturePoliteFetcher().Map(Jan2025, FixtureResponse.Status(404));
        var items = await Run(Ctx(http));

        Assert.Empty(Leads(items));
        var state = LastState(items);
        Assert.Contains("2025-01", state.GetProperty("note").GetString());
        Assert.Contains("404", state.GetProperty("note").GetString());
        Assert.False(state.TryGetProperty("lastMonth", out var lm) && lm.ValueKind == JsonValueKind.String);
    }

    [Fact]
    public async Task Checkpoint_prevents_reprocessing_the_same_file()
    {
        var http = JanFetcher();
        var first = await Run(Ctx(http));
        var checkpoint = first.OfType<ConnectorCheckpoint>().Last().StateJson;

        var second = await Run(Ctx(http, state: checkpoint));

        Assert.Single(http.Requests);           // nessuna nuova richiesta: il file 2025-01 e' gia' stato elaborato
        Assert.Empty(Leads(second));
        Assert.Contains("Nessun nuovo file", LastState(second).GetProperty("note").GetString());
        Assert.Equal("2025-01", LastState(second).GetProperty("lastMonth").GetString());
    }

    [Fact]
    public async Task Backlog_is_processed_in_order_and_404_months_are_skipped_without_advancing_over_them()
    {
        var http = new FixturePoliteFetcher()
            .Map(Feb2025, FixtureResponse.Status(404))
            .Map(Mar2025, FixtureResponse.Binary(AnacZipTestSupport.Zip(SampleCsv())));
        var state = """{"lastMonth":"2025-01"}""";
        var items = await Run(Ctx(http, now: new DateTimeOffset(2025, 4, 10, 0, 0, 0, TimeSpan.Zero), state: state));

        Assert.Equal([Feb2025, Mar2025], http.RequestedUrls.Select(u => u.AbsoluteUri));
        Assert.Equal(6, Leads(items).Count);
        var last = LastState(items);
        Assert.Equal("2025-03", last.GetProperty("lastMonth").GetString());
        Assert.Equal("cig_csv_2025_03.zip", last.GetProperty("lastFile").GetString());
        Assert.Contains("2025-02", last.GetProperty("note").GetString());
    }

    [Fact]
    public async Task MaxMonthsPerRun_limits_the_files_processed()
    {
        var http = new FixturePoliteFetcher()
            .Map(Jan2025, FixtureResponse.Binary(AnacZipTestSupport.Zip(SampleCsv())))
            .Map(Feb2025, FixtureResponse.Binary(AnacZipTestSupport.Zip(SampleCsv())));
        var items = await Run(Ctx(http, """{"fromMonth":"2025-01","maxMonthsPerRun":1}""",
            now: new DateTimeOffset(2025, 4, 10, 0, 0, 0, TimeSpan.Zero)));

        Assert.Single(http.Requests);
        Assert.Equal("2025-01", LastState(items).GetProperty("lastMonth").GetString());
    }

    [Fact]
    public async Task FromMonth_is_overridden_by_a_more_recent_checkpoint()
    {
        var http = new FixturePoliteFetcher().Map(Mar2025, FixtureResponse.Status(404));
        await Run(Ctx(http, """{"fromMonth":"2025-01"}""", now: new DateTimeOffset(2025, 4, 10, 0, 0, 0, TimeSpan.Zero),
            state: """{"lastMonth":"2025-02"}"""));

        Assert.Equal([Mar2025], http.RequestedUrls.Select(u => u.AbsoluteUri));
    }

    [Fact]
    public async Task Default_window_without_state_is_the_last_two_published_months()
    {
        var http = new FixturePoliteFetcher().Map(u => true, _ => FixtureResponse.Status(404));
        var items = await Run(ctx: Ctx(http, options: "{}", now: FixedTimeProvider.DefaultNow));   // 2026-12-09

        Assert.Equal(
            ["https://dati.anticorruzione.it/opendata/download/dataset/cig-2026/filesystem/cig_csv_2026_10.zip",
             "https://dati.anticorruzione.it/opendata/download/dataset/cig-2026/filesystem/cig_csv_2026_11.zip"],
            http.RequestedUrls.Select(u => u.AbsoluteUri));
        Assert.Empty(Leads(items));
    }

    // ---- errori e tetti ----

    [Theory]
    [InlineData(403, ConnectorFailureKind.Http)]
    [InlineData(500, ConnectorFailureKind.Http)]
    [InlineData(429, ConnectorFailureKind.Http)]
    public async Task Other_http_errors_are_http_failures_not_notes(int status, ConnectorFailureKind kind)
    {
        var http = new FixturePoliteFetcher().Map(Jan2025, FixtureResponse.Status(status));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(Ctx(http)));
        Assert.Equal(kind, ex.Kind);
        Assert.Contains(status.ToString(), ex.Message);
    }

    [Fact]
    public async Task Download_over_the_cap_fails()
    {
        var ex = await Assert.ThrowsAsync<ConnectorException>(() =>
            Run(Ctx(JanFetcher(), """{"initialLookbackMonths":1,"maxDownloadBytes":1000}""")));
        Assert.Contains("tetto", ex.Message);
    }

    [Fact]
    public async Task Zip_entry_over_the_uncompressed_cap_is_rejected_before_reading()
    {
        var ex = await Assert.ThrowsAsync<ConnectorException>(() =>
            Run(Ctx(JanFetcher(), """{"initialLookbackMonths":1,"maxUncompressedBytes":2000}""")));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
        Assert.Contains("tetto", ex.Message);
    }

    [Fact]
    public async Task Not_a_zip_is_a_parse_failure()
    {
        var http = new FixturePoliteFetcher().Map(Jan2025, FixtureResponse.Text("<html>errore applicativo con 200</html>"));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(Ctx(http)));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task Zip_without_csv_entry_is_a_parse_failure()
    {
        var http = new FixturePoliteFetcher().Map(Jan2025,
            FixtureResponse.Binary(AnacZipTestSupport.ZipOfEntries(("../leggimi.txt", "x"))));
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(Ctx(http)));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public async Task Entry_name_with_path_traversal_is_never_used_as_a_path()
    {
        // La voce si chiama ../evil.csv: viene letta in memoria dallo zip, mai estratta.
        var zip = AnacZipTestSupport.Zip(SampleCsv(), "../evil.csv");
        var http = new FixturePoliteFetcher().Map(Jan2025, FixtureResponse.Binary(zip));
        var items = await Run(Ctx(http));

        Assert.Equal(6, Leads(items).Count);
        Assert.False(File.Exists(Path.Combine(Path.GetTempPath(), "..", "evil.csv")));
    }

    [Fact]
    public async Task Schema_drift_missing_columns_is_a_parse_failure()
    {
        var ex = await Assert.ThrowsAsync<ConnectorException>(() =>
            Run(Ctx(JanFetcher("\"cig\";\"altro\"\n\"X1\";\"y\"\n"))));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
        Assert.Contains("cod_cpv", ex.Message);
    }

    [Fact]
    public async Task Header_only_file_is_success_with_no_leads()
    {
        var items = await Run(Ctx(JanFetcher(SampleCsv().Split('\n')[0] + "\n")));
        Assert.Empty(Leads(items));
    }

    [Fact]
    public async Task Unterminated_quote_is_a_parse_failure()
    {
        var csv = SampleCsv().Split('\n')[0] + "\n\"CIG1;92312000\n";
        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Run(Ctx(JanFetcher(csv))));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    // ---- idempotenza con il sink ----

    [Fact]
    public async Task Same_file_twice_through_the_sink_creates_nothing_the_second_time()
    {
        var sink = new InMemoryLeadSink();
        var prov = new LeadProvenance(1, "ANAC", null, FixedTimeProvider.DefaultNow.UtcDateTime, Reliability.DaVerificare, null, "CC BY-SA 4.0");

        async Task<IReadOnlyList<LeadUpsertResult>> Once() =>
            await sink.UpsertManyAsync(Leads(await Run(Ctx(JanFetcher()))).Select(l => new LeadSubmission(l, prov)).ToList());

        var first = await Once();
        var second = await Once();
        Assert.Equal(6, first.Count(r => r.Outcome == LeadOutcome.Created));
        Assert.All(second, r => Assert.Equal(LeadOutcome.Merged, r.Outcome));
    }

    // ---- opzioni e seed ----

    [Fact]
    public void Seed_declares_browser_ua_with_reason_license_and_robots_check()
    {
        var s = Assert.Single(_c.Seeds);
        Assert.Equal(DataSourceKind.Lead, s.Kind);
        Assert.Equal(UserAgentPolicy.Browser, s.UserAgentPolicy);
        Assert.False(string.IsNullOrWhiteSpace(s.UserAgentExceptionReason));
        Assert.Equal("CC BY-SA 4.0", s.LicenseName);
        Assert.Contains("robots.txt", s.Notes);
        Assert.Contains("2026-12-09", s.Notes);
        _c.ValidateOptions(s.OptionsJson);
        Assert.Equal(ConnectorOutputs.Lead, _c.Outputs);
    }

    [Theory]
    [InlineData("""{"cpv":[]}""")]
    [InlineData("""{"cpv":["92x"]}""")]
    [InlineData("""{"fromMonth":"2025-13"}""")]
    [InlineData("""{"maxMonthsPerRun":0}""")]
    [InlineData("""{"maxSignalsPerEnte":0}""")]
    [InlineData("""{"maxDownloadBytes":0}""")]
    [InlineData("""{"sezioniRegionali":[" "]}""")]
    [InlineData("""{"campoSconosciuto":1}""")]
    public void Invalid_options_are_config_errors(string json)
    {
        var ex = Assert.Throws<ConnectorException>(() => _c.ValidateOptions(json));
        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
    }

    [Theory]
    [InlineData("92312000-1", "92312000")]
    [InlineData("79952000", "79952000")]
    [InlineData(" 79952000-2 ", "79952000")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void CpvKey_strips_the_check_digit(string? input, string? expected) =>
        Assert.Equal(expected, AnacBulkCigConnector.CpvKey(input));

    [Theory]
    [InlineData("SEZIONE REGIONALE TOSCANA", "Toscana")]
    [InlineData("SEZIONE REGIONALE EMILIA ROMAGNA", "Emilia Romagna")]
    [InlineData("SEZIONE REGIONALE CENTRALE", null)]
    [InlineData(null, null)]
    public void RegioneOf_maps_the_section_label(string? input, string? expected) =>
        Assert.Equal(expected, AnacBulkCigConnector.RegioneOf(input));
}
