using System.Globalization;
using System.Text.Json;
using CastingRadar.Application.Connectors;

namespace CastingRadar.Infrastructure.Connectors.OpenCoesione;

internal sealed record OcSubject(string Denominazione, IReadOnlyList<string> Ruoli);

internal sealed record OcProject(
    string Code, string? Url, string? Cup, string? Title, string? Ciclo, decimal? Finanziamento,
    string? Stato, IReadOnlyList<OcSubject> Soggetti);

internal sealed record OcPage(int? Count, string? Next, IReadOnlyList<OcProject> Projects, int Unrecognized);

/// <summary>
/// Parser dell'API <c>/it/api/progetti/</c> (schema verificato 2026-12-09). Un progetto senza soggetti e' valido ma non
/// produce lead; e' "non riconosciuto" un elemento che non e' un oggetto o non ha <c>cod_locale_progetto</c>.
/// </summary>
internal static class OpenCoesioneParser
{
    public static OcPage ParsePage(string? body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body ?? string.Empty);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
                throw new ConnectorException(ConnectorFailureKind.Parse, "OpenCoesione: risposta senza 'results'");
            int? count = root.TryGetProperty("count", out var c) && c.TryGetInt32(out var ci) ? ci : null;
            var next = Str(root, "next");
            var projects = new List<OcProject>();
            var unrecognized = 0;
            foreach (var r in results.EnumerateArray())
            {
                var code = r.ValueKind == JsonValueKind.Object ? Str(r, "cod_locale_progetto") : null;
                if (code is null) { unrecognized++; continue; }
                var subjects = new List<OcSubject>();
                if (r.TryGetProperty("soggetti", out var ss) && ss.ValueKind == JsonValueKind.Array)
                    foreach (var s in ss.EnumerateArray())
                    {
                        var name = s.ValueKind == JsonValueKind.Object ? Str(s, "denominazione") : null;
                        if (name is null) continue;
                        var roles = s.TryGetProperty("ruoli", out var rr) && rr.ValueKind == JsonValueKind.Array
                            ? rr.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList()
                            : [];
                        subjects.Add(new OcSubject(name, roles));
                    }
                projects.Add(new OcProject(code, Str(r, "url"), Str(r, "cup"), Str(r, "oc_titolo_progetto"),
                    Str(r, "oc_descr_ciclo"), ParseMoney(Str(r, "oc_finanz_tot_pub_netto")), Str(r, "oc_stato_progetto"), subjects));
            }
            return new OcPage(count, next, projects, unrecognized);
        }
        catch (JsonException ex)
        {
            throw new ConnectorException(ConnectorFailureKind.Parse, "OpenCoesione: JSON non valido", ex);
        }
    }

    /// <summary>Importi in formato italiano senza separatore delle migliaia ("156362795,71").</summary>
    internal static decimal? ParseMoney(string? s) =>
        !string.IsNullOrWhiteSpace(s)
        && decimal.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : null;

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString())
            ? v.GetString()!.Trim() : null;
}
