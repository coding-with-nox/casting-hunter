using System.Runtime.CompilerServices;
using System.Text;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.Common;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Infrastructure.Connectors.CkanImport;

/// <summary>
/// WP9: import generico da un dataset CKAN (design §6.9). Esecuzione su richiesta (Q10): le fonti sono seminate con
/// <c>ScheduleMode.Manual</c> e partono da <c>POST /api/sources/{id}/run</c>. Una <c>DataSource</c> per dataset:
/// options <c>apiBase</c> + <c>datasetId</c> (o <c>resourceUrl</c>), <c>resourceFormat</c>/<c>resourceName</c>,
/// <c>columnMap</c> verso i campi lead. Una risorsa irraggiungibile (404/500) e' <c>ConnectorException(Http)</c>, non un crash;
/// una colonna mappata assente dall'intestazione e' <c>Parse</c> (deriva di schema o pagina HTML al posto del CSV).
/// </summary>
public sealed class CkanImportConnector : IDataSourceConnector
{
    public const string Type = "ckan-import";
    private const string DatiGovApi = "https://www.dati.gov.it/opendata/api/3/action";
    private const int DefaultMaxRows = 20_000;
    private const int HardMaxRows = 200_000;
    private const long MaxBytes = 25L * 1024 * 1024;
    private static readonly char[] Separators = [';', ',', '\t', '|'];

    static CkanImportConnector() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public string ConnectorType => Type;
    public DataSourceKind Kind => DataSourceKind.Lead;
    public ConnectorOutputs Outputs => ConnectorOutputs.Lead;

    public IReadOnlyList<DataSourceSeed> Seeds { get; } =
    [
        new DataSourceSeed(
            Name: "dati.gov.it - Associazioni di spettacolo dal vivo (Umbria, L.R. 17/04)",
            Kind: DataSourceKind.Lead,
            BaseUrl: "https://dati.regione.umbria.it",
            ScheduleMode: ScheduleMode.Manual,
            OptionsJson: """
                {"apiBase":"https://www.dati.gov.it/opendata/api/3/action","datasetId":"associazioni-di-spettacolo-dal-vivo-2023-l-r-17-04","resourceFormat":"CSV","separator":";","encoding":"auto","columnMap":{"denominazione":"ASSOCIAZIONI/IMPRESE","comune":"COMUNE","provincia":"PROVINCIA","tipologia":"CATEGORIA"},"defaultRegione":"Umbria"}
                """.Trim(),
            LicenseName: "CC BY 4.0",
            LicenseUrl: "https://creativecommons.org/licenses/by/4.0/deed.it",
            LicenseNotes: "Licenza dichiarata nel catalogo dati.gov.it (verifica 2026-12-09). Attribuzione a Regione Umbria. "
                + "Il CSV contiene anche email/PEC: non importate (il lead non ha il campo, dato commerciale da verificare).",
            RobotsPolicy: RobotsPolicy.Respect,
            UserAgentPolicy: UserAgentPolicy.Honest,
            Region: SourceRegion.Italy,
            Regione: "Umbria",
            Category: "Lead",
            Priority: 120,
            IsOfficial: true,
            IsEnabled: true,
            Notes: "Verifica 2026-12-09: CSV 200 UTF-8 con separatore ';' e intestazione ASSOCIAZIONI/IMPRESE;INDIRIZZO SEDE;COMUNE;CAP;PROVINCIA;CATEGORIA;EMAIL;PEC, circa 75 righe. "
                + "robots.txt di dati.regione.umbria.it: nessun divieto; dati.gov.it/robots.txt risponde 403 (trattato come consentito, solo l'API CKAN pubblica). "
                + "La risorsa e' risolta per formato CSV: prima risorsa del dataset (le versioni OLD seguono); verificare dopo ogni aggiornamento annuale. "
                + "Esecuzione su richiesta (Q10)."),

        new DataSourceSeed(
            Name: "dati.gov.it - Censimento spazi di pubblico spettacolo (Lazio)",
            Kind: DataSourceKind.Lead,
            BaseUrl: "https://dati.lazio.it",
            ScheduleMode: ScheduleMode.Manual,
            OptionsJson: """
                {"apiBase":"https://www.dati.gov.it/opendata/api/3/action","datasetId":"censimento-degli-spazi-di-pubblico-spettacolo","resourceFormat":"CSV","encoding":"auto","columnMap":{"denominazione":"DENOMINAZIONE"},"defaultRegione":"Lazio","defaultTipologia":"Spazio di pubblico spettacolo"}
                """.Trim(),
            LicenseName: "n.d.",
            LicenseUrl: null,
            LicenseNotes: "Licenza non verificata (da verificare su dati.lazio.it).",
            RobotsPolicy: RobotsPolicy.Respect,
            UserAgentPolicy: UserAgentPolicy.Honest,
            Region: SourceRegion.Italy,
            Regione: "Lazio",
            Category: "Lead",
            Priority: 130,
            IsOfficial: true,
            IsEnabled: false,
            Notes: "DISABILITATA: verifica 2026-12-09, il download del CSV da dati.lazio.it risponde HTTP 500 (anche per gli altri albi Lazio). "
                + "Intestazioni e columnMap NON verificati (il nome colonna DENOMINAZIONE e' un segnaposto da verificare con un campione). "
                + "robots.txt dati.lazio.it: Crawl-Delay 10, Disallow /api/ (si usa l'API del catalogo dati.gov.it, non quella del portale). "
                + "Altri albi Lazio individuati (bande/gruppi corali amatoriali, festival del folklore) esclusi: fuori target professionale. "
                + "Riabilitare dopo aver verificato risorsa e columnMap."),

        new DataSourceSeed(
            Name: "dati.toscana.it - rt-luoghispett (Luoghi dello spettacolo)",
            Kind: DataSourceKind.Lead,
            BaseUrl: "https://dati.toscana.it",
            ScheduleMode: ScheduleMode.Manual,
            OptionsJson: """
                {"apiBase":"https://www.dati.gov.it/opendata/api/3/action","datasetId":"regione-toscana-i-luoghi-dello-spettacolo","resourceFormat":"CSV","encoding":"auto","columnMap":{"denominazione":"DENOMINAZIONE"},"defaultRegione":"Toscana","defaultTipologia":"Luogo dello spettacolo"}
                """.Trim(),
            LicenseName: "CC BY",
            LicenseUrl: "http://www.opendefinition.org/licenses/cc-by",
            LicenseNotes: "Licenza cc-by dichiarata su dati.toscana.it (dataset rt-luoghispett, verifica 2026-12-09); il catalogo dati.gov.it riporta 'Licenza Sconosciuta'.",
            RobotsPolicy: RobotsPolicy.Respect,
            UserAgentPolicy: UserAgentPolicy.Honest,
            Region: SourceRegion.Italy,
            Regione: "Toscana",
            Category: "Lead",
            Priority: 110,
            IsOfficial: true,
            IsEnabled: false,
            Notes: "DISABILITATA: verifica 2026-12-09, la risorsa CSV http://servizi.toscana.it/RT/mappe/LuoghiAllxOD.csv risponde 404 "
                + "(anche XML/JSON indicati dal catalogo); metadati fermi al 2023-09-05. Schema NON verificato: columnMap segnaposto da verificare. "
                + "robots.txt dati.toscana.it: Disallow /api/ (si usa l'API del catalogo dati.gov.it, dataset regione-toscana-i-luoghi-dello-spettacolo); servizi.toscana.it: nessun divieto. "
                + "Riabilitare quando la risorsa torna disponibile.")
    ];

    public void ValidateOptions(string? optionsJson)
    {
        var o = ConnectorOptions.Parse<CkanImportOptions>(optionsJson);
        var hasDirect = !string.IsNullOrWhiteSpace(o.ResourceUrl);
        if (hasDirect)
            ConnectorOptions.Require(IsHttpUrl(o.ResourceUrl!), "Opzione 'resourceUrl' non valida (http/https assoluto)");
        else
        {
            ConnectorOptions.Require(!string.IsNullOrWhiteSpace(o.ApiBase) && IsHttpUrl(o.ApiBase!), "Opzione 'apiBase' mancante o non valida (http/https assoluto)");
            ConnectorOptions.Require(!string.IsNullOrWhiteSpace(o.DatasetId), "Opzione 'datasetId' mancante (oppure indicare 'resourceUrl')");
        }
        ConnectorOptions.Require(!string.IsNullOrWhiteSpace(o.ResourceFormat), "Opzione 'resourceFormat' vuota");
        ConnectorOptions.Require(!string.IsNullOrWhiteSpace(o.ColumnMap.Denominazione), "Opzione 'columnMap.denominazione' obbligatoria");
        ConnectorOptions.Require(o.Separator is null or { Length: 1 }, "Opzione 'separator' deve essere un solo carattere");
        ConnectorOptions.Require(ResolveEncoding(o.Encoding) is not null || string.Equals(o.Encoding, "auto", StringComparison.OrdinalIgnoreCase),
            $"Opzione 'encoding' non supportata: '{o.Encoding}'");
        ConnectorOptions.RequireRange("maxRows", o.MaxRows, 1, HardMaxRows);
    }

    public async IAsyncEnumerable<ConnectorItem> FetchAsync(ConnectorContext ctx, [EnumeratorCancellation] CancellationToken ct)
    {
        ValidateOptions(ctx.Source.OptionsJson);
        var o = ctx.GetOptions<CkanImportOptions>();
        var maxRows = Math.Min(o.MaxRows ?? DefaultMaxRows, HardMaxRows);

        var resourceUrl = await ResolveResourceAsync(ctx, o, ct);
        var bytes = await DownloadAsync(ctx.Http, resourceUrl, ct);

        var encoding = ResolveEncoding(o.Encoding) ?? DetectEncoding(bytes);
        if (LooksLikeHtml(bytes, encoding))
            throw new ConnectorException(ConnectorFailureKind.Parse, "La risorsa e' una pagina HTML, non un CSV");
        var separator = o.Separator is { Length: 1 } s ? s[0] : DetectSeparator(bytes, encoding);
        var map = o.ColumnMap;
        var origin = $"ckan:{o.DatasetId ?? resourceUrl.Host}";

        using var stream = new MemoryStream(bytes, writable: false);
        var reader = CsvRecordReader.ReadAsync(stream, new CsvReaderOptions { Separator = separator, Encoding = encoding }, ct);

        var rows = 0;
        var skippedNoName = 0;
        var skippedPersons = 0;
        var headerChecked = false;
        await foreach (var rec in ReadSafe(reader, ct))
        {
            if (!headerChecked)
            {
                headerChecked = true;
                CheckHeaders(rec, map);
            }
            if (++rows > maxRows) break;

            var name = Clean(rec[map.Denominazione!]);
            if (name is null) { skippedNoName++; continue; }

            var cf = map.CodiceFiscale is null ? null : Clean(rec[map.CodiceFiscale]);
            // Q9: CF di persona fisica (16 caratteri) scartato salvo opzione esplicita.
            if (!o.AllowNaturalPersons && LeadKey.IsNaturalPerson(cf)) { skippedPersons++; continue; }

            yield return new LeadCandidate(
                Denominazione: name,
                CodiceFiscale: LeadKey.NormalizeCodiceFiscale(cf),
                Comune: Cell(rec, map.Comune),
                Provincia: Cell(rec, map.Provincia),
                Regione: Cell(rec, map.Regione) ?? Clean(o.DefaultRegione),
                SourceUrl: resourceUrl.AbsoluteUri,
                Website: NormalizeWebsite(Cell(rec, map.Sito)),
                Tipologia: Cell(rec, map.Tipologia) ?? Clean(o.DefaultTipologia),
                OriginRef: origin);
        }

        if (skippedPersons > 0)
            ctx.Logger.LogInformation("CKAN import: {Count} righe con CF di persona fisica scartate ({Origin})", skippedPersons, origin);
        if (skippedNoName > 0)
            ctx.Logger.LogInformation("CKAN import: {Count} righe senza denominazione ignorate ({Origin})", skippedNoName, origin);
        if (!headerChecked)
            ctx.Logger.LogWarning("CKAN import: risorsa vuota ({Origin})", origin);
    }

    private static async Task<Uri> ResolveResourceAsync(ConnectorContext ctx, CkanImportOptions o, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(o.ResourceUrl)) return new Uri(o.ResourceUrl);
        var url = await new CkanApi(ctx.Http).ResolveResourceUrlAsync(
            new Uri(o.ApiBase!), o.DatasetId!, o.ResourceFormat, o.ResourceName, ct);
        return url ?? throw new ConnectorException(ConnectorFailureKind.Http,
            $"Nessuna risorsa {o.ResourceFormat} nel dataset '{o.DatasetId}'");
    }

    private static async Task<byte[]> DownloadAsync(IPoliteFetcher http, Uri url, CancellationToken ct)
    {
        await using var stream = await http.OpenReadAsync(url, new FetchOptions { MaxResponseBytes = MaxBytes }, ct);
        using var ms = new MemoryStream();
        var buf = new byte[81920];
        int n;
        while ((n = await stream.ReadAsync(buf, ct)) > 0)
        {
            if (ms.Length + n > MaxBytes)
                throw new ConnectorException(ConnectorFailureKind.Http, $"Risorsa oltre il tetto di {MaxBytes} byte");
            ms.Write(buf, 0, n);
        }
        return ms.ToArray();
    }

    /// <summary>InvalidDataException del lettore CSV (record anomalo, virgolette aperte) diventa Parse.</summary>
    private static async IAsyncEnumerable<CsvRecord> ReadSafe(IAsyncEnumerable<CsvRecord> source, [EnumeratorCancellation] CancellationToken ct)
    {
        await using var e = source.GetAsyncEnumerator(ct);
        while (true)
        {
            try
            {
                if (!await e.MoveNextAsync()) yield break;
            }
            catch (InvalidDataException ex)
            {
                throw new ConnectorException(ConnectorFailureKind.Parse, $"CSV non valido: {ex.Message}", ex);
            }
            yield return e.Current;
        }
    }

    private static void CheckHeaders(CsvRecord first, CkanColumnMap map)
    {
        var headers = first.Headers ?? [];
        var known = new HashSet<string>(headers.Select(h => h.Trim()), StringComparer.OrdinalIgnoreCase);
        var missing = new[] { map.Denominazione, map.CodiceFiscale, map.Comune, map.Provincia, map.Regione, map.Tipologia, map.Sito }
            .Where(c => !string.IsNullOrWhiteSpace(c) && !known.Contains(c!.Trim()))
            .ToList();
        if (missing.Count > 0)
            throw new ConnectorException(ConnectorFailureKind.Parse,
                $"CSV: colonne mappate non trovate nell'intestazione: {string.Join(", ", missing)}");
    }

    private static string? Cell(CsvRecord rec, string? column) => column is null ? null : Clean(rec[column]);

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    internal static string? NormalizeWebsite(string? s)
    {
        if (s is null) return null;
        var candidate = s.Contains("://", StringComparison.Ordinal) ? s : "https://" + s;
        return Uri.TryCreate(candidate, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" && u.Host.Contains('.')
            ? u.AbsoluteUri : null;
    }

    private static bool IsHttpUrl(string s) => Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Scheme is "http" or "https";

    private static Encoding? ResolveEncoding(string name) => name.Trim().ToLowerInvariant() switch
    {
        "utf-8" or "utf8" => new UTF8Encoding(false),
        "iso-8859-1" or "latin1" => Encoding.Latin1,
        "windows-1252" or "cp1252" => Encoding.GetEncoding(1252),
        _ => null,
    };

    /// <summary>BOM UTF-8 o contenuto UTF-8 valido = UTF-8; altrimenti windows-1252 (superinsieme pratico di ISO-8859-1).</summary>
    internal static Encoding DetectEncoding(byte[] bytes)
    {
        try
        {
            new UTF8Encoding(false, throwOnInvalidBytes: true).GetCharCount(bytes);
            return new UTF8Encoding(false);
        }
        catch (ArgumentException)
        {
            return Encoding.GetEncoding(1252);
        }
    }

    /// <summary>Un portale che risponde 200 con una pagina di errore/login al posto del file.</summary>
    internal static bool LooksLikeHtml(byte[] bytes, Encoding encoding) =>
        encoding.GetString(bytes, 0, Math.Min(bytes.Length, 512)).TrimStart('\uFEFF', ' ', '\r', '\n', '\t')
            .StartsWith('<');

    /// <summary>Separatore piu' frequente nella prima riga (fuori dalle virgolette). Default ';'.</summary>
    internal static char DetectSeparator(byte[] bytes, Encoding encoding)
    {
        var head = encoding.GetString(bytes, 0, Math.Min(bytes.Length, 8192));
        var counts = new int[Separators.Length];
        var inQuotes = false;
        foreach (var ch in head)
        {
            if (ch == '"') inQuotes = !inQuotes;
            else if (!inQuotes && ch is '\r' or '\n') break;
            else if (!inQuotes)
            {
                var i = Array.IndexOf(Separators, ch);
                if (i >= 0) counts[i]++;
            }
        }
        var best = Array.IndexOf(counts, counts.Max());
        return counts[best] == 0 ? ';' : Separators[best];
    }
}
