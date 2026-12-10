using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.Ted;

/// <summary>
/// WP5: TED (Tenders Electronic Daily) API v3 (design §6.5). Verificata il 2026-12-09:
/// <c>POST https://api.ted.europa.eu/v3/notices/search</c> con corpo JSON
/// <c>{"query": "&lt;query esperta&gt;", "fields": [...], "limit": N, "page": P}</c>; risposta
/// <c>{notices:[...], totalNoticeCount, iterationNextToken, timedOut}</c>. <c>limit</c> massimo 250, pagine da 1,
/// pagina oltre la fine = <c>notices: []</c>. Query composta dalle options:
/// <c>classification-cpv IN (...) AND place-of-performance IN (...) AND publication-date&gt;=yyyyMMdd</c>.
/// Produce un <see cref="BandoCandidate"/> per gli avvisi di gara aperti e, con <c>emitLeads</c>, un
/// <see cref="LeadCandidate"/> per la stazione appaltante (segnale GaraSpettacolo). Scoring (<c>opportunity</c>) e
/// destinatario sono scelte delle options.
/// </summary>
public sealed partial class TedConnector : IDataSourceConnector
{
    public const string Type = "ted-v3";
    public const string SourceName = "TED - Tenders Electronic Daily (API v3)";
    public const string DefaultEndpoint = "https://api.ted.europa.eu/v3/notices/search";
    private const int HardMaxPages = 100;
    private const long MaxResponseBytes = 20 * 1024 * 1024;
    private const int MaxTitleChars = 400;
    private const int MaxBodyChars = 6000;
    private const int MaxDescriptions = 6;

    /// <summary>Campi richiesti a TED (nomi validati contro l'elenco restituito dall'API sui campi non supportati).</summary>
    internal static readonly string[] RequestedFields =
    [
        "publication-number", "notice-identifier", "notice-type", "publication-date", "dispatch-date",
        "title-proc", "title-lot", "description-proc", "description-lot",
        "buyer-name", "organisation-name-buyer", "buyer-identifier", "organisation-identifier-buyer",
        "buyer-city", "organisation-city-buyer", "buyer-country", "organisation-internet-address-buyer",
        "classification-cpv", "place-of-performance", "estimated-value-lot", "estimated-value-cur-lot",
        "deadline-receipt-tender-date-lot", "deadline-date-lot", "procedure-identifier",
    ];

    public string ConnectorType => Type;
    public DataSourceKind Kind => DataSourceKind.Bando;
    public ConnectorOutputs Outputs => ConnectorOutputs.Bando | ConnectorOutputs.Lead;

    public IReadOnlyList<DataSourceSeed> Seeds { get; } =
    [
        new DataSourceSeed(
            Name: SourceName,
            Kind: DataSourceKind.Bando,
            BaseUrl: DefaultEndpoint,
            ScheduleMode: ScheduleMode.Interval,
            IntervalMinutes: 10080,
            // Q1: bandi con destinatario Compagnia + profilo `opportunity` + lead CRM. Q7: tutta Italia, CPV 923*/79952000.
            OptionsJson: """
                {"cpv":["92312000","923*","79952000"],"placeOfPerformance":["IT*"],"overlapDays":3,"pageSize":100,"defaultDestinatario":"Compagnia","emitLeads":true,"scoringProfile":"opportunity"}
                """.Trim(),
            LicenseName: "Riuso dati UE",
            LicenseUrl: null,
            LicenseNotes: "Condizioni di riuso dei dati TED da verificare sull'avviso legale del portale; indicare la fonte (TED, Publications Office UE).",
            RobotsPolicy: RobotsPolicy.Respect,
            UserAgentPolicy: UserAgentPolicy.Honest,
            Region: SourceRegion.Europe,
            Regione: null,
            Category: "Gare",
            Priority: 100,
            IsOfficial: true,
            IsEnabled: true,
            MinDelayMs: null,
            Notes: "Verifica 2026-12-09: robots.txt di api.ted.europa.eu risponde 404 (nessuna restrizione); API pubblica senza chiave, POST JSON. "
                + "Il CPV 923* include anche servizi non artistici (spiaggia 92332000, giostre 92331000): la pertinenza e' dello scoring. "
                + "Duplicati con ANAC PVL per gli stessi appalti accettati (Q12).")
    ];

    public void ValidateOptions(string? optionsJson)
    {
        var o = ConnectorOptions.Parse<TedOptions>(optionsJson);
        ConnectorOptions.Require(o.Cpv.Count > 0, "Opzione 'cpv' vuota");
        foreach (var c in o.Cpv)
            ConnectorOptions.Require(CpvPattern().IsMatch(c ?? string.Empty), $"Opzione 'cpv' non valida: '{c}' (cifre, '*' finale ammesso)");
        ConnectorOptions.Require(o.PlaceOfPerformance.Count > 0, "Opzione 'placeOfPerformance' vuota");
        foreach (var p in o.PlaceOfPerformance)
            ConnectorOptions.Require(PlacePattern().IsMatch(p ?? string.Empty), $"Opzione 'placeOfPerformance' non valida: '{p}' (codice paese/NUTS, '*' finale ammesso)");
        ConnectorOptions.RequireRange("pageSize", o.PageSize, 1, 250);
        ConnectorOptions.RequireRange("overlapDays", o.OverlapDays, 0, 30);
        ConnectorOptions.RequireRange("initialLookbackDays", o.InitialLookbackDays, 1, 3650);
        ConnectorOptions.RequireRange("maxPages", o.MaxPages, 1, 500);
        ConnectorOptions.Require(o.Languages.Count > 0 && o.Languages.All(l => !string.IsNullOrWhiteSpace(l)), "Opzione 'languages' vuota o con valori vuoti");
        ConnectorOptions.Require(o.BandoNoticeTypePrefixes.All(t => !string.IsNullOrWhiteSpace(t)), "Opzione 'bandoNoticeTypePrefixes' contiene valori vuoti");
    }

    public async IAsyncEnumerable<ConnectorItem> FetchAsync(ConnectorContext ctx, [EnumeratorCancellation] CancellationToken ct)
    {
        ValidateOptions(ctx.Source.OptionsJson);
        var o = ctx.GetOptions<TedOptions>();
        var endpoint = new Uri(string.IsNullOrWhiteSpace(ctx.Source.BaseUrl) ? DefaultEndpoint : ctx.Source.BaseUrl!);

        var now = ctx.Clock.GetUtcNow().UtcDateTime;
        var start = ctx.SinceUtc is { } since ? since.AddDays(-o.OverlapDays) : now.AddDays(-o.InitialLookbackDays);
        if (start > now) start = now;
        var query = BuildQuery(o, start);
        var maxPages = Math.Min(o.MaxPages ?? HardMaxPages, HardMaxPages);

        var fetched = 0;
        var unrecognized = 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (var page = 1; page <= maxPages; page++)
        {
            ct.ThrowIfCancellationRequested();
            var parsed = await FetchPageAsync(ctx, endpoint, query, o.PageSize, page, ct);
            if (parsed.TimedOut)
                throw new ConnectorException(ConnectorFailureKind.Timeout, "TED: ricerca scaduta lato server (timedOut)");
            if (parsed.Notices.Count == 0) break;
            fetched += parsed.Notices.Count;

            foreach (var notice in parsed.Notices)
            {
                var number = TedModels.First(notice, "publication-number", o.Languages);
                if (number is null) { unrecognized++; continue; }
                if (!seen.Add(number)) continue;

                var type = TedModels.First(notice, "notice-type", o.Languages);
                if (type is not null && o.BandoNoticeTypePrefixes.Any(p => type.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                    yield return MapBando(notice, number, o);

                if (o.EmitLeads && MapLead(notice, number, o) is { } lead)
                    yield return lead;
            }

            if (parsed.Total is { } total ? fetched >= total : parsed.Notices.Count < o.PageSize) break;
        }

        if (unrecognized > 0)
            throw new ConnectorException(ConnectorFailureKind.Parse,
                $"TED: schema non riconosciuto per {unrecognized} avvisi su {fetched} (publication-number assente)");
    }

    /// <summary>Query esperta TED. Le liste sono validate (cifre/lettere e '*'), quindi nessuna iniezione di sintassi.</summary>
    internal static string BuildQuery(TedOptions o, DateTime startUtc) =>
        $"classification-cpv IN ({string.Join(' ', o.Cpv.Select(c => c.Trim()))})"
        + $" AND place-of-performance IN ({string.Join(' ', o.PlaceOfPerformance.Select(p => p.Trim().ToUpperInvariant()))})"
        + $" AND publication-date>={startUtc.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}";

    internal static string BuildRequestBody(string query, int limit, int page) =>
        JsonSerializer.Serialize(new { query, fields = RequestedFields, limit, page });

    private static async Task<TedPage> FetchPageAsync(ConnectorContext ctx, Uri endpoint, string query, int limit, int page, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(BuildRequestBody(query, limit, page), Encoding.UTF8, "application/json"),
        };
        var resp = await ctx.Http.SendAsync(request, new FetchOptions { Accept = "application/json", MaxResponseBytes = MaxResponseBytes }, ct);
        if (!resp.IsSuccess)
            throw new ConnectorException(ConnectorFailureKind.Http, $"HTTP {resp.StatusCode}{ErrorDetail(resp.Body)}");
        if (string.IsNullOrWhiteSpace(resp.Body))
            throw new ConnectorException(ConnectorFailureKind.Parse, "Risposta TED vuota");
        try
        {
            return TedModels.ParsePage(resp.Body);
        }
        catch (JsonException ex)
        {
            throw new ConnectorException(ConnectorFailureKind.Parse, $"Risposta TED non valida: {ex.Message}", ex);
        }
    }

    /// <summary>L'API TED risponde 400 con <c>{"message": "..."}</c> (es. errore di sintassi della query): lo si riporta.</summary>
    private static string ErrorDetail(string? body)
    {
        if (string.IsNullOrWhiteSpace(body)) return string.Empty;
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String
                && m.GetString() is { Length: > 0 } msg)
                return ": " + Truncate(msg, 200);
        }
        catch (JsonException) { /* corpo non JSON: nessun dettaglio */ }
        return string.Empty;
    }

    internal static string PublicUrl(JsonElement notice, string publicationNumber)
    {
        // links.html.{LINGUA} verificato; con link assenti si costruisce l'URL canonico dalla publication-number.
        if (notice.TryGetProperty("links", out var links) && links.ValueKind == JsonValueKind.Object
            && links.TryGetProperty("html", out var html) && html.ValueKind == JsonValueKind.Object)
        {
            foreach (var lang in new[] { "ITA", "ENG" })
                if (html.TryGetProperty(lang, out var u) && u.ValueKind == JsonValueKind.String
                    && Uri.TryCreate(u.GetString(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
                    return uri.AbsoluteUri;
        }
        return $"https://ted.europa.eu/en/notice/-/detail/{Uri.EscapeDataString(publicationNumber)}";
    }

    private static string? Title(JsonElement n, TedOptions o)
    {
        // notice-title non e' usato: e' sempre nella lingua del paese/localizzato ("Paese - Tipo - Titolo") e non in ita/eng.
        var t = TedModels.First(n, "title-proc", o.Languages) ?? TedModels.First(n, "title-lot", o.Languages);
        return t is null ? null : Truncate(TedModels.CleanText(t), MaxTitleChars);
    }

    internal static BandoCandidate MapBando(JsonElement n, string number, TedOptions o)
    {
        var title = Title(n, o) ?? number;
        var deadlines = TedModels.Values(n, "deadline-receipt-tender-date-lot", o.Languages)
            .Concat(TedModels.Values(n, "deadline-date-lot", o.Languages))
            .Select(TedModels.ParseDate).OfType<DateTime>().ToList();
        DateTime? deadline = deadlines.Count == 0 ? null : deadlines.Max();

        return new BandoCandidate(
            Title: title,
            SourceUrl: PublicUrl(n, number),
            BodyText: BuildBody(n, number, title, o),
            ExternalId: number,
            IssuerName: BuyerName(n, o),
            ApplicationUrl: null,
            PublishedAt: TedModels.ParseDate(TedModels.First(n, "publication-date", o.Languages)),
            Deadline: deadline,
            // Il luogo di esecuzione e' espresso in codici NUTS (non nomi): resta nel testo, non in Location.
            Location: null,
            Destinatario: o.DefaultDestinatario,
            Discipline: null,
            Role: null,
            IssuerType: "Stazione appaltante");
    }

    internal static LeadCandidate? MapLead(JsonElement n, string number, TedOptions o)
    {
        var name = BuyerName(n, o);
        if (name is null) return null;

        // Il CF e' valido solo per enti italiani; per altri paesi l'identificativo non e' un CF.
        var italian = TedModels.Values(n, "buyer-country", o.Languages).Any(c => c.Equals("ITA", StringComparison.OrdinalIgnoreCase));
        var rawCf = italian
            ? TedModels.First(n, "organisation-identifier-buyer", o.Languages) ?? TedModels.First(n, "buyer-identifier", o.Languages)
            : null;
        if (!o.AllowNaturalPersons && LeadKey.IsNaturalPerson(rawCf)) return null; // Q9

        var (comune, provincia) = TedModels.SplitCity(TedModels.First(n, "organisation-city-buyer", o.Languages)
                                                      ?? TedModels.First(n, "buyer-city", o.Languages));
        var title = Title(n, o) ?? number;
        var type = TedModels.First(n, "notice-type", o.Languages);
        var website = TedModels.First(n, "organisation-internet-address-buyer", o.Languages);

        return new LeadCandidate(
            Denominazione: name,
            CodiceFiscale: LeadKey.NormalizeCodiceFiscale(rawCf),
            Comune: comune, Provincia: provincia, Regione: null,
            SourceUrl: PublicUrl(n, number),
            Website: website is not null && Uri.TryCreate(website, UriKind.Absolute, out var w) && w.Scheme is "http" or "https" ? website : null,
            Tipologia: "Stazione appaltante",
            OriginRef: $"ted:{number}",
            Signals: [new LeadSignal("GaraSpettacolo", Truncate($"{NoticeTypeLabel(type)}: {title}", 300), number,
                TedModels.ParseDate(TedModels.First(n, "publication-date", o.Languages)))]);
    }

    private static string? BuyerName(JsonElement n, TedOptions o) =>
        TedModels.First(n, "organisation-name-buyer", o.Languages) is { } a ? TedModels.CleanText(a)
        : TedModels.First(n, "buyer-name", o.Languages) is { } b ? TedModels.CleanText(b)
        : null;

    private static string BuildBody(JsonElement n, string number, string title, TedOptions o)
    {
        var sb = new StringBuilder();
        var proc = TedModels.First(n, "description-proc", o.Languages);
        if (proc is not null && !string.Equals(TedModels.CleanText(proc), title, StringComparison.Ordinal))
            sb.AppendLine(TedModels.CleanText(proc));
        var lots = TedModels.Values(n, "description-lot", o.Languages).Select(TedModels.CleanText)
            .Where(d => d.Length > 0 && !string.Equals(d, title, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal).ToList();
        foreach (var d in lots.Take(MaxDescriptions)) sb.AppendLine("- " + d);
        if (lots.Count > MaxDescriptions) sb.AppendLine($"(altri {lots.Count - MaxDescriptions} lotti)");

        var type = TedModels.First(n, "notice-type", o.Languages);
        sb.AppendLine($"Avviso TED {number}, tipo {NoticeTypeLabel(type)}");
        if (BuyerName(n, o) is { } buyer) sb.AppendLine($"Stazione appaltante: {buyer}");

        var cpv = TedModels.Values(n, "classification-cpv", o.Languages).Distinct(StringComparer.Ordinal).ToList();
        if (cpv.Count > 0) sb.AppendLine("CPV: " + string.Join(", ", cpv.Take(10)));

        var nuts = TedModels.Values(n, "place-of-performance", o.Languages)
            .Where(p => p.Length > 3).Distinct(StringComparer.Ordinal).ToList();
        if (nuts.Count > 0) sb.AppendLine("Luogo di esecuzione (NUTS): " + string.Join(", ", nuts.Take(10)));

        var values = TedModels.Values(n, "estimated-value-lot", o.Languages).Select(TedModels.ParseDecimal).OfType<decimal>().Distinct().ToList();
        if (values.Count > 0)
        {
            var cur = TedModels.First(n, "estimated-value-cur-lot", o.Languages) ?? "EUR";
            sb.AppendLine("Valore stimato per lotto: "
                + string.Join(", ", values.Take(5).Select(v => v.ToString("0.##", CultureInfo.InvariantCulture)))
                + $" {cur}" + (values.Count > 5 ? " (altri valori omessi)" : ""));
        }
        return Truncate(sb.ToString().TrimEnd(), MaxBodyChars);
    }

    private static string NoticeTypeLabel(string? t) => string.IsNullOrWhiteSpace(t) ? "avviso" : t;

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..(max - 1)].TrimEnd() + "…";

    [GeneratedRegex(@"^\d{2,8}\*?$")]
    private static partial Regex CpvPattern();

    [GeneratedRegex(@"^[A-Za-z0-9]{2,5}\*?$")]
    private static partial Regex PlacePattern();
}
