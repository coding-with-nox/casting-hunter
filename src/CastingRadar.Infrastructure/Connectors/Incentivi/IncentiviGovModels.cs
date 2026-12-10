using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.Incentivi;

/// <summary>
/// Una riga di OpenData_Incentivi (CSV o JSON, stesse 50 colonne; verificato 2026-12-09). Valori vuoti o fatti di soli
/// spazi (frequenti: " ") = null. Nel CSV tutto e' testo; nel JSON importi e anni sono numeri o null.
/// </summary>
internal sealed partial class IncentivoRow(IReadOnlyDictionary<string, string> fields)
{
    public string? Get(string column) =>
        fields.TryGetValue(column, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;

    public string? ExternalId => Get("ID_Incentivo") ?? Get("idBando");
    public string? Title => Get("Titolo");

    /// <summary>Le liste multivalore usano la sequenza letterale <c>\,</c> (es. "Impresa\,Professionista"), mai la virgola sola.</summary>
    public IReadOnlyList<string> List(string column) =>
        Split(Get(column), "\\,");

    /// <summary>Codici ATECO: separati da ';', con prefisso opzionale "ATECO 2025:" sul primo.</summary>
    public IReadOnlyList<string> AtecoCodes() =>
        Split(Get("Codici_ATECO"), ";").Select(t => AtecoPrefix().Replace(t, "")).Where(t => t.Length > 0).ToList();

    private static List<string> Split(string? value, string separator) =>
        value is null ? [] : value.Split(separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    [GeneratedRegex(@"^ATECO\s*\d{4}\s*:\s*")]
    private static partial Regex AtecoPrefix();
}

internal static partial class IncentiviGovParser
{
    /// <summary>Colonne indispensabili: la loro assenza indica un cambio di schema.</summary>
    internal static readonly string[] RequiredColumns = ["Titolo", "Link_istituzionale", "Data_chiusura", "Codici_ATECO", "Settore_Attivita", "Regioni"];

    public static async IAsyncEnumerable<IncentivoRow> ReadCsvAsync(Stream stream, [EnumeratorCancellation] CancellationToken ct)
    {
        var checkedHeader = false;
        await foreach (var rec in CsvRecordReader.ReadAsync(stream, new CsvReaderOptions { Separator = ',' }, ct))
        {
            if (!checkedHeader)
            {
                checkedHeader = true;
                var missing = RequiredColumns.Where(c => rec.Headers is null || !rec.Headers.Contains(c, StringComparer.OrdinalIgnoreCase)).ToList();
                if (missing.Count > 0)
                    throw new ConnectorException(ConnectorFailureKind.Parse, $"Incentivi: schema CSV non riconosciuto (colonne assenti: {string.Join(", ", missing)})");
            }
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < rec.Headers!.Count && i < rec.Fields.Count; i++) map.TryAdd(rec.Headers[i], rec.Fields[i]);
            yield return new IncentivoRow(map);
        }
    }

    public static async IAsyncEnumerable<IncentivoRow> ReadJsonAsync(Stream stream, [EnumeratorCancellation] CancellationToken ct)
    {
        var first = true;
        await foreach (var el in JsonSerializer.DeserializeAsyncEnumerable<JsonElement>(stream, topLevelValues: false, cancellationToken: ct))
        {
            if (el.ValueKind != JsonValueKind.Object)
                throw new ConnectorException(ConnectorFailureKind.Parse, "Incentivi: schema JSON non riconosciuto (elemento non oggetto)");
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in el.EnumerateObject())
                map.TryAdd(p.Name, p.Value.ValueKind switch
                {
                    JsonValueKind.String => p.Value.GetString() ?? "",
                    JsonValueKind.Number => p.Value.GetRawText(),
                    // Nel JSON le liste (Regioni, Settore_Attivita, Tipologia_Soggetto, ...) sono array: le si porta alla
                    // forma del CSV ("a\,b"; per i codici ATECO "a; b") cosi' il resto del connettore e' unico.
                    JsonValueKind.Array => string.Join(
                        p.Name.Equals("Codici_ATECO", StringComparison.OrdinalIgnoreCase) ? "; " : "\\,",
                        p.Value.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString())),
                    _ => "", // null, bool, oggetti: non usati dal connettore
                });
            if (first)
            {
                first = false;
                var missing = RequiredColumns.Where(c => !map.ContainsKey(c)).ToList();
                if (missing.Count > 0)
                    throw new ConnectorException(ConnectorFailureKind.Parse, $"Incentivi: schema JSON non riconosciuto (campi assenti: {string.Join(", ", missing)})");
            }
            yield return new IncentivoRow(map);
        }
    }

    public static DateTime? ParseDate(string? s) =>
        s is { Length: >= 10 } && DateTime.TryParseExact(s[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? DateTime.SpecifyKind(d, DateTimeKind.Utc)
            : null;

    /// <summary>Importi come "339782.02", "5.4E7", "700000.0".</summary>
    public static decimal? ParseAmount(string? s) =>
        decimal.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;

    /// <summary>Confronto per cifre, senza punti: "90.01", "90.1" e "90" appartengono al prefisso "90"; "90.0" ~ "90.01".</summary>
    public static bool AtecoMatches(string code, string prefix)
    {
        var c = code.Replace(".", "").Trim();
        var p = prefix.Replace(".", "").Trim();
        return p.Length > 0 && c.Length > 0 && char.IsAsciiDigit(c[0]) && c.StartsWith(p, StringComparison.Ordinal);
    }
}
