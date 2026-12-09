using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.Common;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Infrastructure.Connectors.AnacBulk;

/// <summary>
/// WP2: ANAC bulk mensile dei CIG (design §6.2), dataset BDNCP open data. Verificato il 2026-12-09:
/// <c>https://dati.anticorruzione.it/opendata/download/dataset/cig-{yyyy}/filesystem/cig_csv_{yyyy}_{MM}.zip</c>
/// (gennaio 2025: zip 20,8 MB, CSV 91,9 MB, 112.879 righe, header di 58 colonne, separatore ';', UTF-8).
/// Lo zip e' scaricato in un file temporaneo con tetto (<see cref="IPoliteFetcher.DownloadToTempFileAsync"/>), il CSV e'
/// letto in streaming e filtrato riga per riga su <c>cod_cpv</c> (prime 8 cifre) / <c>sezione_regionale</c> / <c>provincia</c>;
/// i match sono aggregati per ente (CF) e restituiti come <see cref="LeadCandidate"/> con un segnale per CIG.
/// Mese non ancora pubblicato (404) = nessun errore: nota nel checkpoint. Il checkpoint (<c>lastMonth</c>) evita di
/// rielaborare lo stesso file. Q9: enti con CF di persona fisica (16 caratteri) scartati.
/// </summary>
public sealed partial class AnacBulkCigConnector : IDataSourceConnector
{
    public const string Type = "anac-bulk-cig";
    public const string SourceName = "ANAC - Open data CIG (bulk mensile)";
    internal const string DownloadRoot = "https://dati.anticorruzione.it/opendata/download/dataset";
    private const string DatasetPage = "https://dati.anticorruzione.it/opendata/dataset";
    private const int MaxCandidateMonths = 24;
    private const int MaxDescriptionChars = 300;
    private static readonly string[] RequiredColumns =
        ["cig", "oggetto_gara", "cod_cpv", "cf_amministrazione_appaltante", "denominazione_amministrazione_appaltante"];

    private static readonly JsonSerializerOptions StateJsonOptions = new(JsonSerializerDefaults.Web);

    public string ConnectorType => Type;
    public DataSourceKind Kind => DataSourceKind.Lead;
    public ConnectorOutputs Outputs => ConnectorOutputs.Lead;

    public IReadOnlyList<DataSourceSeed> Seeds { get; } =
    [
        new DataSourceSeed(
            Name: SourceName,
            Kind: DataSourceKind.Lead,
            BaseUrl: DownloadRoot,
            ScheduleMode: ScheduleMode.Interval,
            // Settimanale: i mesi non ancora pubblicati costano una sola richiesta 404, il checkpoint evita il rilavoro.
            IntervalMinutes: 10080,
            OptionsJson: """
                {"cpv":["92312000","923*","79952000"],"maxSignalsPerEnte":20,"maxMonthsPerRun":3,"initialLookbackMonths":2}
                """.Trim(),
            LicenseName: "CC BY-SA 4.0",
            LicenseUrl: "https://creativecommons.org/licenses/by-sa/4.0/",
            LicenseNotes: "Dati BDNCP di ANAC (dati.anticorruzione.it): attribuzione ad ANAC, condivisione allo stesso modo.",
            RobotsPolicy: RobotsPolicy.Respect,
            UserAgentPolicy: UserAgentPolicy.Browser,
            UserAgentExceptionReason:
                "Il firewall di ANAC rifiuta i client non-browser (verifica della ricerca 2026-12-08). Un test isolato del "
                + "2026-12-09 con UA 'CastingRadar/1.0' su package_show e sul download ha ricevuto 200/206: rivalutare il passaggio a Honest.",
            Region: SourceRegion.Italy,
            Regione: null,
            Category: "P2",
            Priority: 100,
            IsOfficial: true,
            IsEnabled: true,
            MinDelayMs: null,
            Notes: "Verifica 2026-12-09: robots.txt dell'host risponde 404 (nessuna restrizione). Dataset cig-2025 presente "
                + "(file mensili 2025_01..), cig-2026 NON ancora pubblicato: i mesi 2026 rispondono 404 (run Success con nota). "
                + "Gennaio 2025: zip 20,8 MB, CSV 91,9 MB, 112.879 righe di cui 1.041 con CPV 923*/79952000 (505 enti). "
                + "Primo run con backfill: opzione fromMonth (yyyy-MM). Perimetro nazionale (Q7).")
    ];

    public void ValidateOptions(string? optionsJson)
    {
        var o = ConnectorOptions.Parse<AnacBulkOptions>(optionsJson);
        ConnectorOptions.Require(o.Cpv.Count > 0, "Opzione 'cpv' vuota");
        foreach (var c in o.Cpv)
            ConnectorOptions.Require(CpvPattern().IsMatch(c ?? string.Empty), $"Opzione 'cpv' non valida: '{c}' (cifre, '*' finale ammesso)");
        ConnectorOptions.Require(o.SezioniRegionali.All(s => !string.IsNullOrWhiteSpace(s)), "Opzione 'sezioniRegionali' contiene valori vuoti");
        ConnectorOptions.Require(o.Province.All(s => !string.IsNullOrWhiteSpace(s)), "Opzione 'province' contiene valori vuoti");
        ConnectorOptions.RequireRange("maxSignalsPerEnte", o.MaxSignalsPerEnte, 1, 200);
        ConnectorOptions.RequireRange("maxMonthsPerRun", o.MaxMonthsPerRun, 1, 12);
        ConnectorOptions.RequireRange("initialLookbackMonths", o.InitialLookbackMonths, 1, MaxCandidateMonths);
        ConnectorOptions.Require(o.MaxDownloadBytes is > 0 and <= 2L * 1024 * 1024 * 1024, "Opzione 'maxDownloadBytes' fuori intervallo (1 B - 2 GB)");
        ConnectorOptions.Require(o.MaxUncompressedBytes is > 0 and <= 8L * 1024 * 1024 * 1024, "Opzione 'maxUncompressedBytes' fuori intervallo (1 B - 8 GB)");
        ConnectorOptions.Require(o.FromMonth is null || MonthKey.TryParse(o.FromMonth, out _), "Opzione 'fromMonth' non valida (atteso yyyy-MM)");
    }

    public async IAsyncEnumerable<ConnectorItem> FetchAsync(ConnectorContext ctx, [EnumeratorCancellation] CancellationToken ct)
    {
        ValidateOptions(ctx.Source.OptionsJson);
        var o = ctx.GetOptions<AnacBulkOptions>();
        var filter = new RowFilter(o);
        var state = ReadState(ctx.StateJson);

        var now = ctx.Clock.GetUtcNow().UtcDateTime;
        var lastPublishable = MonthKey.From(now).AddMonths(-1); // il file di un mese e' completo solo a mese concluso
        var months = Candidates(o, state, lastPublishable);

        var processed = 0;
        var missing = new List<string>();
        var current = state;

        foreach (var month in months)
        {
            if (processed >= o.MaxMonthsPerRun) break;
            ct.ThrowIfCancellationRequested();

            var url = new Uri($"{DownloadRoot}/cig-{month.Year}/filesystem/cig_csv_{month.Year}_{month.Month:00}.zip");
            string path;
            try
            {
                path = await ctx.Http.DownloadToTempFileAsync(url, o.MaxDownloadBytes, ct);
            }
            catch (ConnectorException ex) when (IsNotFound(ex))
            {
                missing.Add(month.ToString());
                ctx.Logger.LogInformation("ANAC bulk: file {Month} non ancora pubblicato (HTTP 404)", month);
                continue;
            }

            var file = await AggregateAsync(path, month, o, filter, ctx.Logger, ct);
            foreach (var lead in file.Leads) yield return lead;

            processed++;
            current = new BulkState(month.ToString(), $"cig_csv_{month.Year}_{month.Month:00}.zip",
                file.Rows, file.Matched, file.Leads.Count, file.NaturalPersonsSkipped, null);
            ctx.Logger.LogInformation(
                "ANAC bulk {Month}: {Rows} righe, {Matched} con CPV/filtri, {Leads} enti, {Skipped} persone fisiche scartate",
                month, file.Rows, file.Matched, file.Leads.Count, file.NaturalPersonsSkipped);
            yield return new ConnectorCheckpoint(JsonSerializer.Serialize(current, StateJsonOptions));
        }

        // Nota di run: mesi non ancora pubblicati o nulla da fare. Il checkpoint mantiene l'ultimo mese elaborato.
        var note = missing.Count > 0
            ? $"Mesi non ancora pubblicati (HTTP 404): {string.Join(", ", missing)}"
            : months.Count == 0 ? "Nessun nuovo file mensile da elaborare" : null;
        if (note is not null)
        {
            ctx.Logger.LogInformation("ANAC bulk: {Note}", note);
            yield return new ConnectorCheckpoint(JsonSerializer.Serialize(current with { Note = note }, StateJsonOptions));
        }
    }

    // ---- elaborazione di un file mensile ----

    private sealed record FileResult(long Rows, long Matched, int NaturalPersonsSkipped, List<LeadCandidate> Leads);

    private sealed class EnteAccumulator(string denominazione, string? cf, string? regione)
    {
        public string Denominazione { get; } = denominazione;
        public string? CodiceFiscale { get; } = cf;
        public string? Regione { get; } = regione;
        public Dictionary<string, LeadSignal> SignalsByCig { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private static async Task<FileResult> AggregateAsync(
        string tempPath, MonthKey month, AnacBulkOptions o, RowFilter filter, ILogger logger, CancellationToken ct)
    {
        var enti = new Dictionary<string, EnteAccumulator>(StringComparer.Ordinal);
        long rows = 0, matched = 0;
        var skippedNatural = new HashSet<string>(StringComparer.Ordinal);
        var checkedHeader = false;
        try
        {
            await foreach (var r in AnacZipCsv.ReadAsync(tempPath, o.MaxUncompressedBytes, ct))
            {
                if (!checkedHeader)
                {
                    AnacZipCsv.RequireColumns(r, $"cig {month}", RequiredColumns);
                    checkedHeader = true;
                }
                rows++;
                if (!filter.Matches(r)) continue;
                matched++;

                var denominazione = AnacZipCsv.Clean(r["denominazione_amministrazione_appaltante"]);
                var cf = LeadKey.NormalizeCodiceFiscale(r["cf_amministrazione_appaltante"]);
                if (denominazione is null) continue; // nessun nome = nulla da proporre al CRM
                if (!o.AllowNaturalPersons && LeadKey.IsNaturalPerson(r["cf_amministrazione_appaltante"]))
                {
                    skippedNatural.Add(LeadKey.For(denominazione, null, r["cf_amministrazione_appaltante"]));
                    continue;
                }

                var key = LeadKey.For(denominazione, null, cf);
                if (!enti.TryGetValue(key, out var ente))
                    enti[key] = ente = new EnteAccumulator(denominazione, cf, RegioneOf(r["sezione_regionale"]));

                var cig = AnacZipCsv.Clean(r["cig"]);
                if (cig is null || ente.SignalsByCig.ContainsKey(cig)) continue;
                ente.SignalsByCig[cig] = BuildSignal(r, cig);
            }
        }
        finally
        {
            TryDelete(tempPath);
        }

        if (skippedNatural.Count > 0)
            logger.LogInformation("ANAC bulk {Month}: {Count} enti con CF di persona fisica scartati (Q9)", month, skippedNatural.Count);

        var sourceUrl = $"{DatasetPage}/cig-{month.Year}";
        var leads = enti.Values
            .OrderBy(e => e.Denominazione, StringComparer.Ordinal)
            .Select(e => new LeadCandidate(
                Denominazione: e.Denominazione,
                CodiceFiscale: e.CodiceFiscale,
                // Il file non riporta la sede dell'ente: la provincia/il luogo della gara non e' la sede (da verificare), non usato.
                Comune: null, Provincia: null, Regione: e.Regione,
                SourceUrl: sourceUrl,
                Tipologia: "Stazione appaltante",
                OriginRef: $"anac-bulk:{month}",
                Signals: e.SignalsByCig.Values
                    .OrderByDescending(s => s.Date ?? DateTime.MinValue)
                    .ThenBy(s => s.Reference, StringComparer.Ordinal)
                    .Take(o.MaxSignalsPerEnte)
                    .ToList()))
            .ToList();
        return new FileResult(rows, matched, skippedNatural.Count, leads);
    }

    private static LeadSignal BuildSignal(CsvRecord r, string cig)
    {
        var oggetto = AnacZipCsv.Clean(r["oggetto_lotto"]) ?? AnacZipCsv.Clean(r["oggetto_gara"]) ?? cig;
        var parts = new List<string>();
        if (CpvKey(r["cod_cpv"]) is { Length: > 0 } cpv) parts.Add($"CPV {cpv}");
        if (decimal.TryParse(r["importo_lotto"], NumberStyles.Number, CultureInfo.InvariantCulture, out var importo))
            parts.Add($"importo {importo.ToString("0.##", CultureInfo.InvariantCulture)} EUR");
        var suffix = parts.Count == 0 ? "" : $" [{string.Join(", ", parts)}]";
        var head = Truncate(oggetto, MaxDescriptionChars - suffix.Length);
        DateTime? date = DateTime.TryParseExact(r["data_pubblicazione"], "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var d) ? d : null;
        return new LeadSignal("GaraSpettacolo", head + suffix, cig, date);
    }

    // ---- filtro in streaming ----

    private sealed class RowFilter(AnacBulkOptions o)
    {
        private readonly string[] _exact = o.Cpv.Where(c => !c.EndsWith('*')).Select(c => c.Trim()).ToArray();
        private readonly string[] _prefix = o.Cpv.Where(c => c.EndsWith('*')).Select(c => c.Trim().TrimEnd('*')).ToArray();

        public bool Matches(CsvRecord r)
        {
            var cpv = CpvKey(r["cod_cpv"]);
            if (cpv is null) return false;
            if (!_exact.Any(e => cpv == e) && !_prefix.Any(p => cpv.StartsWith(p, StringComparison.Ordinal))) return false;
            if (o.SezioniRegionali.Count > 0)
            {
                var sez = r["sezione_regionale"];
                if (sez is null || !o.SezioniRegionali.Any(f => sez.Contains(f.Trim(), StringComparison.OrdinalIgnoreCase))) return false;
            }
            if (o.Province.Count > 0)
            {
                var prov = r["provincia"]?.Trim();
                if (prov is null || !o.Province.Any(f => string.Equals(f.Trim(), prov, StringComparison.OrdinalIgnoreCase))) return false;
            }
            return true;
        }
    }

    /// <summary>Cifre del CPV prima del '-' della cifra di controllo (es. "92312000-1" -> "92312000"). Vuoto = null.</summary>
    internal static string? CpvKey(string? cod)
    {
        if (string.IsNullOrWhiteSpace(cod)) return null;
        var t = cod.Trim();
        var dash = t.IndexOf('-');
        if (dash >= 0) t = t[..dash];
        return t.Length == 0 ? null : t;
    }

    /// <summary>"SEZIONE REGIONALE TOSCANA" -> "Toscana"; "SEZIONE REGIONALE CENTRALE" (enti nazionali) o assente -> null.</summary>
    internal static string? RegioneOf(string? sezione)
    {
        var s = AnacZipCsv.Clean(sezione);
        if (s is null) return null;
        const string prefix = "SEZIONE REGIONALE ";
        if (s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) s = s[prefix.Length..];
        return s.Equals("CENTRALE", StringComparison.OrdinalIgnoreCase) ? null : AnacZipCsv.Title(s);
    }

    // ---- mesi e checkpoint ----

    private static List<MonthKey> Candidates(AnacBulkOptions o, BulkState state, MonthKey lastPublishable)
    {
        MonthKey start;
        var fromState = MonthKey.TryParse(state.LastMonth, out var last) ? last.AddMonths(1) : (MonthKey?)null;
        var fromOption = MonthKey.TryParse(o.FromMonth, out var f) ? f : (MonthKey?)null;
        var defaultStart = lastPublishable.AddMonths(-(o.InitialLookbackMonths - 1));
        start = fromState ?? fromOption ?? defaultStart;

        var list = new List<MonthKey>();
        for (var m = start; m.CompareTo(lastPublishable) <= 0 && list.Count < MaxCandidateMonths; m = m.AddMonths(1))
            list.Add(m);
        return list;
    }

    private static bool IsNotFound(ConnectorException ex) =>
        ex.Kind == ConnectorFailureKind.Http && ex.Message.Contains("404", StringComparison.Ordinal);

    internal sealed record BulkState(string? LastMonth, string? LastFile, long Rows, long Matched, int Leads, int NaturalPersonsSkipped, string? Note);

    private static BulkState ReadState(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new BulkState(null, null, 0, 0, 0, 0, null);
        try
        {
            return JsonSerializer.Deserialize<BulkState>(json, StateJsonOptions) ?? new BulkState(null, null, 0, 0, 0, 0, null);
        }
        catch (JsonException)
        {
            return new BulkState(null, null, 0, 0, 0, 0, null); // checkpoint illeggibile: si riparte dalla finestra di default
        }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static string Truncate(string s, int max) =>
        max < 1 ? string.Empty : s.Length <= max ? s : s[..(max - 1)].TrimEnd() + "…";

    [GeneratedRegex(@"^\d{2,8}\*?$")]
    private static partial Regex CpvPattern();

    /// <summary>Mese di calendario ordinabile, "yyyy-MM".</summary>
    internal readonly partial record struct MonthKey(int Year, int Month) : IComparable<MonthKey>
    {
        public static MonthKey From(DateTime d) => new(d.Year, d.Month);

        public MonthKey AddMonths(int n)
        {
            var idx = Year * 12 + (Month - 1) + n;
            return new MonthKey(idx / 12, idx % 12 + 1);
        }

        public static bool TryParse(string? s, out MonthKey key)
        {
            key = default;
            if (s is null || !MonthPattern().IsMatch(s)) return false;
            key = new MonthKey(int.Parse(s[..4], CultureInfo.InvariantCulture), int.Parse(s[5..], CultureInfo.InvariantCulture));
            return true;
        }

        public int CompareTo(MonthKey other) => (Year * 12 + Month).CompareTo(other.Year * 12 + other.Month);
        public override string ToString() => $"{Year:0000}-{Month:00}";

        [GeneratedRegex(@"^\d{4}-(0[1-9]|1[0-2])$")]
        private static partial Regex MonthPattern();
    }
}
