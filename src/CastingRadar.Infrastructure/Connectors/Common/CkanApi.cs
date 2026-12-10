using System.Text.Json;
using CastingRadar.Application.Connectors;

namespace CastingRadar.Infrastructure.Connectors.Common;

public sealed record CkanResource(string? Id, string? Name, string? Format, string? Url);
public sealed record CkanPackage(string Id, string Name, string? Title, IReadOnlyList<CkanResource> Resources);
public sealed record CkanSearchResult(int Count, IReadOnlyList<CkanPackage> Results);

/// <summary>
/// Client minimale dell'API CKAN (package_list / package_show / package_search) sopra IPoliteFetcher.
/// <c>apiBase</c> e' la radice dell'action API, es. https://www.dati.gov.it/opendata/api/3/action
/// Errori: HTTP non 2xx = ConnectorException(Http), JSON inatteso o success=false = Parse.
/// </summary>
public sealed class CkanApi(IPoliteFetcher http)
{
    public async Task<IReadOnlyList<string>> PackageListAsync(Uri apiBase, CancellationToken ct = default)
    {
        var result = await CallAsync(apiBase, "package_list", null, ct);
        if (result.ValueKind != JsonValueKind.Array) throw Parse("package_list: risultato non e' un array");
        return result.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToList();
    }

    public async Task<CkanPackage> PackageShowAsync(Uri apiBase, string id, CancellationToken ct = default)
    {
        var result = await CallAsync(apiBase, "package_show", $"id={Uri.EscapeDataString(id)}", ct);
        return ParsePackage(result);
    }

    public async Task<CkanSearchResult> PackageSearchAsync(Uri apiBase, string query, int rows = 20, int start = 0, CancellationToken ct = default)
    {
        var result = await CallAsync(apiBase, "package_search",
            $"q={Uri.EscapeDataString(query)}&rows={rows}&start={start}", ct);
        var count = result.TryGetProperty("count", out var c) && c.TryGetInt32(out var ci) ? ci : 0;
        var list = result.TryGetProperty("results", out var r) && r.ValueKind == JsonValueKind.Array
            ? r.EnumerateArray().Select(ParsePackage).ToList()
            : [];
        return new CkanSearchResult(count, list);
    }

    /// <summary>
    /// URL della risorsa di un dataset: preferisce il formato richiesto (default CSV), opzionalmente per nome
    /// (contiene, case-insensitive). null se nessuna risorsa con URL valido.
    /// </summary>
    public async Task<Uri?> ResolveResourceUrlAsync(
        Uri apiBase, string datasetId, string format = "CSV", string? nameContains = null, CancellationToken ct = default)
    {
        var pkg = await PackageShowAsync(apiBase, datasetId, ct);
        var candidates = pkg.Resources
            .Where(r => Uri.TryCreate(r.Url, UriKind.Absolute, out var u) && u.Scheme is "http" or "https")
            .Where(r => string.Equals(r.Format, format, StringComparison.OrdinalIgnoreCase))
            .Where(r => nameContains is null || (r.Name?.Contains(nameContains, StringComparison.OrdinalIgnoreCase) ?? false))
            .ToList();
        return candidates.Count == 0 ? null : new Uri(candidates[0].Url!);
    }

    private async Task<JsonElement> CallAsync(Uri apiBase, string action, string? query, CancellationToken ct)
    {
        var baseStr = apiBase.ToString().TrimEnd('/');
        var url = new Uri($"{baseStr}/{action}" + (query is null ? "" : "?" + query));
        var resp = await http.GetAsync(url, new FetchOptions { Accept = "application/json" }, ct);
        if (!resp.IsSuccess) throw new ConnectorException(ConnectorFailureKind.Http, $"HTTP {resp.StatusCode}");
        try
        {
            using var doc = JsonDocument.Parse(resp.Body ?? string.Empty);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("success", out var ok) || ok.ValueKind != JsonValueKind.True
                || !root.TryGetProperty("result", out var result))
                throw Parse($"{action}: risposta CKAN non riconosciuta");
            return result.Clone();
        }
        catch (JsonException ex)
        {
            throw new ConnectorException(ConnectorFailureKind.Parse, $"{action}: JSON non valido", ex);
        }
    }

    private static CkanPackage ParsePackage(JsonElement p)
    {
        if (p.ValueKind != JsonValueKind.Object) throw Parse("package: oggetto atteso");
        var resources = p.TryGetProperty("resources", out var rs) && rs.ValueKind == JsonValueKind.Array
            ? rs.EnumerateArray().Select(r => new CkanResource(Str(r, "id"), Str(r, "name"), Str(r, "format"), Str(r, "url"))).ToList()
            : [];
        return new CkanPackage(Str(p, "id") ?? string.Empty, Str(p, "name") ?? string.Empty, Str(p, "title"), resources);
    }

    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static ConnectorException Parse(string m) => new(ConnectorFailureKind.Parse, m);
}
