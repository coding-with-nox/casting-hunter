using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CastingRadar.Infrastructure.Connectors.EuSedia;

/// <summary>Una pagina di risposta della search API SEDIA, parsata in modo difensivo.</summary>
internal sealed record EuSediaPage(int? TotalResults, IReadOnlyList<JsonElement> Results);

internal static partial class EuSediaModels
{
    public static EuSediaPage ParsePage(string body)
    {
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return new(null, []);
        int? total = root.TryGetProperty("totalResults", out var t) && t.ValueKind == JsonValueKind.Number && t.TryGetInt32(out var n) ? n : null;
        var results = new List<JsonElement>();
        if (root.TryGetProperty("results", out var arr) && arr.ValueKind == JsonValueKind.Array)
            foreach (var r in arr.EnumerateArray()) results.Add(r.Clone());
        return new(total, results);
    }

    /// <summary>Primo valore stringa non vuoto di <c>metadata[name]</c> (array di stringhe) o null.</summary>
    public static string? Meta(JsonElement result, string name) => MetaAll(result, name).FirstOrDefault();

    public static IEnumerable<string> MetaAll(JsonElement result, string name)
    {
        if (!result.TryGetProperty("metadata", out var md) || md.ValueKind != JsonValueKind.Object) yield break;
        if (!md.TryGetProperty(name, out var v)) yield break;
        if (v.ValueKind == JsonValueKind.String)
        {
            if (!string.IsNullOrWhiteSpace(v.GetString())) yield return v.GetString()!;
            yield break;
        }
        if (v.ValueKind != JsonValueKind.Array) yield break;
        foreach (var e in v.EnumerateArray())
            if (e.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(e.GetString())) yield return e.GetString()!;
    }

    public static string? Str(JsonElement result, string name) =>
        result.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>ISO 8601 con offset "+0000" / "+0200" (senza due punti) o "Z" -> UTC.</summary>
    public static DateTime? ParseDate(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var m = OffsetWithoutColon().Match(s.Trim());
        var norm = m.Success ? $"{m.Groups[1].Value}:{m.Groups[2].Value}" : s.Trim();
        return DateTimeOffset.TryParse(norm, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d)
            ? d.UtcDateTime : null;
    }

    [GeneratedRegex(@"^(.*[+-]\d{2})(\d{2})$")]
    private static partial Regex OffsetWithoutColon();
}
