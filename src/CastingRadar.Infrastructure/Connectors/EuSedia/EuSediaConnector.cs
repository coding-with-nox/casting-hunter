using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.EuSedia;

/// <summary>
/// EU Funding &amp; Tenders Portal (SEDIA search API). Produce <see cref="BandoCandidate"/> per le call
/// Creative Europe; il Destinatario di default e' Compagnia (decisione Q2). Nessuno stato: il volume e' piccolo
/// (decine di call), quindi ogni run rilegge l'elenco; la dedup e' della pipeline.
/// </summary>
public sealed class EuSediaConnector : IDataSourceConnector
{
    public const string Type = "eu-sedia";
    public const string DefaultEndpoint = "https://api.tech.ec.europa.eu/search-api/prod/rest/search";
    private const int MaxBodyChars = 8000;
    private const long MaxResponseBytes = 10 * 1024 * 1024;

    public string ConnectorType => Type;
    public DataSourceKind Kind => DataSourceKind.Bando;
    public ConnectorOutputs Outputs => ConnectorOutputs.Bando;

    public IReadOnlyList<DataSourceSeed> Seeds { get; } =
    [
        new DataSourceSeed(
            Name: "EU Funding & Tenders (SEDIA)",
            Kind: DataSourceKind.Bando,
            BaseUrl: DefaultEndpoint,
            ScheduleMode: ScheduleMode.Interval,
            IntervalMinutes: 1440,
            LicenseName: "Riuso dati UE",
            LicenseNotes: "Condizioni di riuso da verificare sul portale.",
            UserAgentPolicy: UserAgentPolicy.Honest,
            Region: SourceRegion.Europe,
            Category: "Creative Europe",
            Priority: 100,
            IsOfficial: true,
            Notes: "Verifica 2026-12-09: frameworkProgramme 43251814 restituisce call CREA-CULT e CREA-MEDIA (Creative Europe). " +
                   "I codici status 31094501/31094502 non sono interpretati. robots.txt dell'host API: 404 (nessuna restrizione). " +
                   "Duplicati con la fonte curata Creative Europe MEDIA accettati (Q12)."),
    ];

    public void ValidateOptions(string? optionsJson)
    {
        var o = ConnectorOptions.Parse<EuSediaOptions>(optionsJson);
        ConnectorOptions.RequireRange(nameof(o.PageSize), o.PageSize, 1, 100);
        ConnectorOptions.RequireRange(nameof(o.MaxPagesPerRun), o.MaxPagesPerRun, 1, 100);
        ConnectorOptions.Require(!string.IsNullOrWhiteSpace(o.ApiKey), "Opzione 'apiKey' obbligatoria");
        ConnectorOptions.Require(o.Types.Length > 0 && o.Statuses.Length > 0 && o.FrameworkProgrammes.Length > 0,
            "Opzioni 'types', 'statuses' e 'frameworkProgrammes' non possono essere vuote");
    }

    public async IAsyncEnumerable<ConnectorItem> FetchAsync(ConnectorContext ctx, [EnumeratorCancellation] CancellationToken ct)
    {
        ValidateOptions(ctx.Source.OptionsJson);
        var o = ctx.GetOptions<EuSediaOptions>();
        var endpoint = string.IsNullOrWhiteSpace(ctx.Source.BaseUrl) ? DefaultEndpoint : ctx.Source.BaseUrl!;
        var destinatario = o.DefaultDestinatario ?? Destinatario.Compagnia;
        var maxPages = Math.Min(o.MaxPages ?? o.MaxPagesPerRun, o.MaxPagesPerRun);
        var nowUtc = ctx.Clock.GetUtcNow().UtcDateTime;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var emitted = 0;
        var anyResults = false;

        for (var page = 1; page <= maxPages; page++)
        {
            ct.ThrowIfCancellationRequested();
            var (total, results) = await FetchPageAsync(ctx, o, endpoint, page, ct);
            if (results.Count == 0) break;
            anyResults = true;

            foreach (var r in results)
            {
                var item = Map(r, destinatario, nowUtc);
                if (item is null) continue;
                if (!seen.Add(item.ExternalId ?? item.SourceUrl)) continue;
                emitted++;
                yield return item;
            }

            if (results.Count < o.PageSize) break;
            if (total is { } t && page * o.PageSize >= t) break;
        }

        if (anyResults && emitted == 0)
            throw new ConnectorException(ConnectorFailureKind.Parse, "Schema SEDIA non riconosciuto: risultati senza titolo o URL");
    }

    private static async Task<(int? Total, IReadOnlyList<JsonElement> Results)> FetchPageAsync(
        ConnectorContext ctx, EuSediaOptions o, string endpoint, int page, CancellationToken ct)
    {
        var uri = new Uri($"{endpoint}?apiKey={Uri.EscapeDataString(o.ApiKey)}&text=***&pageSize={o.PageSize}&pageNumber={page}");
        using var request = new HttpRequestMessage(HttpMethod.Post, uri) { Content = BuildBody(o) };
        var resp = await ctx.Http.SendAsync(request, new FetchOptions { Accept = "application/json", MaxResponseBytes = MaxResponseBytes }, ct);
        if (!resp.IsSuccess)
            throw new ConnectorException(ConnectorFailureKind.Http, $"HTTP {resp.StatusCode}");
        if (string.IsNullOrWhiteSpace(resp.Body))
            throw new ConnectorException(ConnectorFailureKind.Parse, "Risposta SEDIA vuota");
        try
        {
            var p = EuSediaModels.ParsePage(resp.Body);
            return (p.TotalResults, p.Results);
        }
        catch (JsonException ex)
        {
            throw new ConnectorException(ConnectorFailureKind.Parse, $"Risposta SEDIA non valida: {ex.Message}", ex);
        }
    }

    /// <summary>Multipart con due parti JSON: <c>query</c> e <c>languages</c>.</summary>
    internal static MultipartFormDataContent BuildBody(EuSediaOptions o)
    {
        var query = new
        {
            @bool = new
            {
                must = new object[]
                {
                    new { terms = new { type = o.Types } },
                    new { terms = new { status = o.Statuses } },
                    new { terms = new { frameworkProgramme = o.FrameworkProgrammes } },
                },
            },
        };
        var content = new MultipartFormDataContent();
        content.Add(new StringContent(JsonSerializer.Serialize(query), Encoding.UTF8, "application/json"), "query");
        content.Add(new StringContent(JsonSerializer.Serialize(o.Languages), Encoding.UTF8, "application/json"), "languages");
        return content;
    }

    internal static BandoCandidate? Map(JsonElement r, Destinatario destinatario, DateTime nowUtc)
    {
        var url = EuSediaModels.Str(r, "url") ?? EuSediaModels.Meta(r, "url");
        var title = HtmlText.Decode(EuSediaModels.Meta(r, "title") ?? EuSediaModels.Meta(r, "callTitle") ?? EuSediaModels.Str(r, "summary"));
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(title)) return null;

        var identifier = EuSediaModels.Meta(r, "identifier");

        var deadlines = EuSediaModels.MetaAll(r, "deadlineDate").Select(EuSediaModels.ParseDate)
            .OfType<DateTime>().OrderBy(d => d).ToList();
        // Piu' cut-off: la prossima scadenza futura; se tutte passate, l'ultima.
        DateTime? deadline = deadlines.Count == 0 ? null
            : deadlines.Cast<DateTime?>().FirstOrDefault(d => d >= nowUtc) ?? deadlines[^1];

        var published = EuSediaModels.ParseDate(EuSediaModels.Meta(r, "esDA_FirstIngestDate"))
                        ?? EuSediaModels.ParseDate(EuSediaModels.Meta(r, "startDate"));

        return new BandoCandidate(
            Title: title,
            SourceUrl: url,
            BodyText: BuildText(r, identifier, deadlines),
            ExternalId: identifier ?? EuSediaModels.Str(r, "reference"),
            IssuerName: "EU Funding & Tenders Portal",
            PublishedAt: published,
            Deadline: deadline,
            Destinatario: destinatario);
    }

    private static string BuildText(JsonElement r, string? identifier, IReadOnlyList<DateTime> deadlines)
    {
        var parts = new List<string>();
        if (identifier is not null) parts.Add($"Riferimento: {identifier}");
        if (EuSediaModels.Meta(r, "callIdentifier") is { } call && call != identifier) parts.Add($"Call: {call}");
        if (EuSediaModels.Meta(r, "budget") is { } budget) parts.Add($"Budget: {budget} EUR");
        if (deadlines.Count > 0) parts.Add("Scadenze: " + string.Join(", ", deadlines.Select(d => d.ToString("yyyy-MM-dd"))));
        var described = false;
        foreach (var field in new[] { "descriptionByte", "description", "destinationDetails", "beneficiaryAdministration" })
        {
            var text = HtmlText.ToPlainText(EuSediaModels.Meta(r, field));
            if (text.Length == 0) continue;
            parts.Add(text);
            described = true;
            break;
        }
        if (!described && HtmlText.ToPlainText(EuSediaModels.Str(r, "content")) is { Length: > 0 } c) parts.Add(c);
        var body = string.Join("\n", parts);
        return body.Length > MaxBodyChars ? body[..MaxBodyChars] : body;
    }
}
