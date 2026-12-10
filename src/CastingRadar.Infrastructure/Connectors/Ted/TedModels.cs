using System.Globalization;
using System.Text.Json;
using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.Ted;

/// <summary>Una pagina della risposta di <c>POST /v3/notices/search</c> (verificata il 2026-12-09).</summary>
internal sealed record TedPage(int? Total, bool TimedOut, IReadOnlyList<JsonElement> Notices);

/// <summary>
/// Accesso difensivo ai campi di un avviso TED. Forme reali dei valori: stringa (<c>publication-number</c>),
/// array di stringhe (<c>place-of-performance</c>, ripetuti per lotto), oggetto lingua-&gt;stringa
/// (<c>title-proc</c>) o lingua-&gt;array (<c>description-lot</c>, <c>buyer-name</c>). Campo assente = vuoto.
/// </summary>
internal static class TedModels
{
    public static TedPage ParsePage(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("notices", out var notices) || notices.ValueKind != JsonValueKind.Array)
            throw new JsonException("Campo 'notices' assente o non array");
        int? total = root.TryGetProperty("totalNoticeCount", out var t) && t.ValueKind == JsonValueKind.Number && t.TryGetInt32(out var n) ? n : null;
        var timedOut = root.TryGetProperty("timedOut", out var to) && to.ValueKind == JsonValueKind.True;
        // Clone: gli elementi sopravvivono al JsonDocument.
        return new TedPage(total, timedOut, notices.EnumerateArray().Select(e => e.Clone()).ToList());
    }

    /// <summary>Tutti i valori testuali del campo (per lingua preferita se localizzato), ordine originale, senza vuoti.</summary>
    public static IReadOnlyList<string> Values(JsonElement notice, string field, IReadOnlyList<string> languages)
    {
        if (notice.ValueKind != JsonValueKind.Object || !notice.TryGetProperty(field, out var v)) return [];
        var result = new List<string>();
        Collect(v, languages, result);
        return result;
    }

    public static string? First(JsonElement notice, string field, IReadOnlyList<string> languages) =>
        Values(notice, field, languages).FirstOrDefault();

    private static void Collect(JsonElement v, IReadOnlyList<string> languages, List<string> into)
    {
        switch (v.ValueKind)
        {
            case JsonValueKind.String:
                if (v.GetString() is { } s && !string.IsNullOrWhiteSpace(s)) into.Add(s.Trim());
                break;
            case JsonValueKind.Number:
                into.Add(v.GetRawText());
                break;
            case JsonValueKind.Array:
                foreach (var e in v.EnumerateArray()) Collect(e, languages, into);
                break;
            case JsonValueKind.Object:
                foreach (var lang in languages)
                    if (v.TryGetProperty(lang, out var l)) { Collect(l, languages, into); return; }
                foreach (var p in v.EnumerateObject()) { Collect(p.Value, languages, into); return; }
                break;
        }
    }

    /// <summary>"2026-06-04+02:00" / "2026-06-04Z" / "2026-06-04" -> data UTC (mezzanotte). Il fuso e' ignorato: conta il giorno.</summary>
    public static DateTime? ParseDate(string? s)
    {
        if (s is null || s.Length < 10) return null;
        return DateTime.TryParseExact(s[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? DateTime.SpecifyKind(d, DateTimeKind.Utc)
            : null;
    }

    public static decimal? ParseDecimal(string? s) =>
        decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;

    public static string CleanText(string? s) => HtmlText.Collapse(HtmlText.Decode(s));

    /// <summary>"PALERMO (PA)" -> ("PALERMO", "PA"). Alcuni enti espongono la sigla di provincia nel campo citta'.</summary>
    public static (string? Comune, string? Provincia) SplitCity(string? city)
    {
        if (string.IsNullOrWhiteSpace(city)) return (null, null);
        var c = city.Trim();
        var open = c.LastIndexOf('(');
        if (open > 0 && c.EndsWith(')') && c.Length - open - 2 == 2)
        {
            var sigla = c[(open + 1)..^1];
            if (sigla.All(char.IsAsciiLetter)) return (c[..open].Trim(), sigla.ToUpperInvariant());
        }
        return (c, null);
    }
}
