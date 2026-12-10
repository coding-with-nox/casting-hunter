using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.Giovanisi;

/// <summary>
/// Bandi di Giovanisi (Regione Toscana) tramite REST API WordPress pubblica (wp/v2/bando).
/// Campi richiesti: id, date, link, title. Nessun contenuto/scadenza: il bando resta "da rivedere"
/// e senza deadline (mai inventata). Paginazione con header X-WP-TotalPages / page=N.
/// </summary>
public sealed class GiovanisiConnector : IDataSourceConnector
{
    public const string Type = "giovanisi-wp";
    internal const string DefaultEndpoint = "https://giovanisi.it/wp-json/wp/v2/bando";
    private const int DefaultMaxPages = 20;

    public string ConnectorType => Type;
    public DataSourceKind Kind => DataSourceKind.Bando;
    public ConnectorOutputs Outputs => ConnectorOutputs.Bando;

    public IReadOnlyList<DataSourceSeed> Seeds { get; } =
    [
        new DataSourceSeed(
            Name: "Giovanisì (API WordPress)",
            Kind: DataSourceKind.Bando,
            BaseUrl: DefaultEndpoint,
            ScheduleMode: ScheduleMode.Interval,
            IntervalMinutes: 1440,
            OptionsJson: """{"perPage":100,"maxPages":20}""",
            LicenseName: "Da verificare",
            LicenseUrl: "https://giovanisi.it",
            LicenseNotes: "Licenza dei contenuti non verificata. Si usano solo titolo, data e link al bando (metadati), nessun testo copiato.",
            RobotsPolicy: RobotsPolicy.Respect,
            UserAgentPolicy: UserAgentPolicy.Honest,
            Region: SourceRegion.Italy,
            Regione: "Toscana",
            Category: "Bandi",
            IsOfficial: true,
            Notes: "robots.txt di giovanisi.it verificato il 2026-12-09: User-agent * senza Disallow su /wp-json/ (solo /wp/wp-admin/). API pubblica senza autenticazione; la risposta espone X-WP-Total e X-WP-TotalPages.")
    ];

    public void ValidateOptions(string? optionsJson)
    {
        var o = ConnectorOptions.Parse<GiovanisiOptions>(optionsJson);
        ConnectorOptions.RequireRange("perPage", o.PerPage, 1, 100);
        ConnectorOptions.RequireRange("maxPages", o.MaxPages, 1, 1000);
        if (o.EndpointUrl is not null)
            ConnectorOptions.Require(
                Uri.TryCreate(o.EndpointUrl, UriKind.Absolute, out var u) && u.Scheme is "http" or "https",
                "Opzione 'endpointUrl' non e' un URL http(s) valido");
    }

    public async IAsyncEnumerable<ConnectorItem> FetchAsync(
        ConnectorContext ctx, [EnumeratorCancellation] CancellationToken ct)
    {
        ValidateOptions(ctx.Source.OptionsJson);
        var o = ConnectorOptions.Parse<GiovanisiOptions>(ctx.Source.OptionsJson);
        var endpoint = (o.EndpointUrl ?? ctx.Source.BaseUrl ?? DefaultEndpoint).TrimEnd('/');
        var maxPages = o.MaxPages ?? DefaultMaxPages;
        var seen = new HashSet<string>();

        for (var page = 1; page <= maxPages; page++)
        {
            ct.ThrowIfCancellationRequested();
            var url = new Uri($"{endpoint}?per_page={o.PerPage}&_fields=id,date,link,title&page={page}");
            var resp = await ctx.Http.GetAsync(url, new FetchOptions { Accept = "application/json" }, ct);

            // WordPress risponde 400 (rest_post_invalid_page_number) oltre l'ultima pagina: fine, non errore.
            if (page > 1 && resp.StatusCode == 400) yield break;
            if (!resp.IsSuccess)
                throw new ConnectorException(ConnectorFailureKind.Http, $"HTTP {resp.StatusCode}");

            var items = ParsePage(resp.Body);
            if (items.Count == 0) yield break;

            foreach (var item in items)
                if (item.ExternalId is null || seen.Add(item.ExternalId))
                    yield return item;

            if (int.TryParse(resp.GetHeader("X-WP-TotalPages"), out var totalPages) && page >= totalPages)
                yield break;
        }
    }

    internal static List<BandoCandidate> ParsePage(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
            throw new ConnectorException(ConnectorFailureKind.Parse, "Risposta vuota");
        JsonDocument doc;
        try { doc = JsonDocument.Parse(body); }
        catch (JsonException ex)
        {
            throw new ConnectorException(ConnectorFailureKind.Parse, $"JSON non valido: {ex.Message}", ex);
        }

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                throw new ConnectorException(ConnectorFailureKind.Parse, "Attesa una lista di bandi");

            var list = new List<BandoCandidate>();
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                if (el.ValueKind != JsonValueKind.Object) continue;
                var link = GetString(el, "link");
                var title = el.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.Object
                    ? HtmlText.Decode(GetString(t, "rendered"))
                    : null;
                // Senza titolo o link non c'e' un bando utilizzabile: si scarta, non si inventa.
                if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(link)) continue;

                var externalId = el.TryGetProperty("id", out var idEl) && idEl.ValueKind == JsonValueKind.Number
                    && idEl.TryGetInt64(out var id)
                    ? id.ToString(CultureInfo.InvariantCulture)
                    : null;

                list.Add(new BandoCandidate(
                    Title: title,
                    SourceUrl: link,
                    BodyText: title,
                    ExternalId: externalId,
                    PublishedAt: ParseLocalDate(GetString(el, "date"))));
            }
            return list;
        }
    }

    private static string? GetString(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>La data WordPress e' l'ora locale del sito (Europe/Rome) senza fuso: la converto in UTC.</summary>
    private static DateTime? ParseLocalDate(string? s)
    {
        if (!DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local)) return null;
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        var tz = RomeZone.Value;
        if (tz is null || tz.IsInvalidTime(local)) return DateTime.SpecifyKind(local, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeToUtc(local, tz);
    }

    private static readonly Lazy<TimeZoneInfo?> RomeZone = new(() =>
    {
        foreach (var id in new[] { "Europe/Rome", "W. Europe Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        return null;
    });
}
