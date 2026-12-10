using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.Common;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Infrastructure.Connectors.AnacPvl;

/// <summary>
/// WP1: ANAC Pubblicita' a Valore Legale (design §6.1). API non documentata, ricavata dal front-end pubblico
/// e verificata il 2026-12-09:
/// <c>GET /api/v0/avvisi-full-text-search?cpv=...&amp;dataPubblicazioneStart=dd/MM/yyyy&amp;dataPubblicazioneEnd=dd/MM/yyyy&amp;page=N&amp;size=S</c>.
/// Il parametro <c>page</c> da solo e' ignorato: la paginazione usa <c>direzionePaginazione=AVANTI</c> e
/// <c>tokenPaginazione=&lt;lastPaginationToken della pagina precedente&gt;</c>; <c>count</c> e' il totale dei risultati.
/// Produce un <see cref="BandoCandidate"/> per gli avvisi di tipologia aperta (<see cref="AnacPvlOptions.BandoTipologie"/>)
/// e, con <c>emitLeads</c>, un <see cref="LeadCandidate"/> per ogni stazione appaltante (segnale GaraSpettacolo).
/// Il profilo di scoring (<c>opportunity</c>) e il destinatario sono scelte delle options, non del connettore.
/// </summary>
public sealed partial class AnacPvlConnector : IDataSourceConnector
{
    public const string Type = "anac-pvl";
    public const string SourceName = "ANAC - Pubblicità a Valore Legale";
    private const string BaseUrl = "https://pubblicitalegale.anticorruzione.it";
    /// <summary>Tetto di sicurezza alle pagine per run quando maxPages non e' impostato.</summary>
    private const int HardMaxPages = 100;
    private const int MaxTitleChars = 400;
    private const int MaxBodyChars = 6000;
    private const int MaxLottiInBody = 10;

    public string ConnectorType => Type;
    public DataSourceKind Kind => DataSourceKind.Bando;
    public ConnectorOutputs Outputs => ConnectorOutputs.Bando | ConnectorOutputs.Lead;

    public IReadOnlyList<DataSourceSeed> Seeds { get; } =
    [
        new DataSourceSeed(
            Name: SourceName,
            Kind: DataSourceKind.Bando,
            BaseUrl: BaseUrl,
            ScheduleMode: ScheduleMode.Interval,
            IntervalMinutes: 1440,
            // Q1: bandi con destinatario Compagnia + profilo di scoring `opportunity` (WP-S) + lead CRM.
            OptionsJson: """
                {"cpv":["92312000","923*","79952000"],"overlapDays":2,"pageSize":50,"defaultDestinatario":"Compagnia","emitLeads":true,"scoringProfile":"opportunity"}
                """.Trim(),
            LicenseName: "Da verificare",
            LicenseUrl: null,
            LicenseNotes: "Licenza della piattaforma PVL non dichiarata (da verificare). I dati BDNCP correlati sono CC BY-SA 4.0: attribuzione ad ANAC.",
            RobotsPolicy: RobotsPolicy.Respect,
            UserAgentPolicy: UserAgentPolicy.Browser,
            UserAgentExceptionReason:
                "Il firewall di ANAC rifiuta i client non-browser (verifica della ricerca 2026-12-08). Un test isolato del "
                + "2026-12-09 con UA 'CastingRadar/1.0' ha ricevuto 200: rivalutare il passaggio a Honest dopo verifica.",
            Region: SourceRegion.Italy,
            Regione: null,
            Category: "P1",
            Priority: 100,
            IsOfficial: true,
            IsEnabled: true,
            MinDelayMs: null,
            Notes: "Verifica 2026-12-09: robots.txt dell'host risponde 200 text/html (SPA Angular) senza direttive, nessun divieto. "
                + "URL pubblica dell'avviso (/bandi|/esiti|/avvisi/{idAvviso}) dedotta dalle route del front-end: da verificare nel browser. "
                + "API non documentata, schema soggetto a deriva. Perimetro nazionale (Q7).")
    ];

    public void ValidateOptions(string? optionsJson)
    {
        var o = ConnectorOptions.Parse<AnacPvlOptions>(optionsJson);
        ConnectorOptions.Require(o.Cpv.Count > 0, "Opzione 'cpv' vuota");
        foreach (var c in o.Cpv)
            ConnectorOptions.Require(CpvPattern().IsMatch(c ?? string.Empty), $"Opzione 'cpv' non valida: '{c}' (cifre, '*' finale ammesso)");
        ConnectorOptions.RequireRange("pageSize", o.PageSize, 1, 100);
        ConnectorOptions.RequireRange("overlapDays", o.OverlapDays, 0, 30);
        ConnectorOptions.RequireRange("initialLookbackDays", o.InitialLookbackDays, 1, 3650);
        ConnectorOptions.RequireRange("maxPages", o.MaxPages, 1, 500);
        ConnectorOptions.Require(o.BandoTipologie.All(t => !string.IsNullOrWhiteSpace(t)), "Opzione 'bandoTipologie' contiene valori vuoti");
    }

    public async IAsyncEnumerable<ConnectorItem> FetchAsync(ConnectorContext ctx, [EnumeratorCancellation] CancellationToken ct)
    {
        var o = ctx.GetOptions<AnacPvlOptions>();
        ValidateOptions(ctx.Source.OptionsJson);

        var now = ctx.Clock.GetUtcNow().UtcDateTime;
        var start = ctx.SinceUtc is { } since ? since.AddDays(-o.OverlapDays) : now.AddDays(-o.InitialLookbackDays);
        if (start > now) start = now;
        var cpv = Uri.EscapeDataString(string.Join(',', o.Cpv.Select(c => c.Trim())));
        var bandoTipologie = new HashSet<string>(o.BandoTipologie, StringComparer.OrdinalIgnoreCase);
        var maxPages = Math.Min(o.MaxPages ?? HardMaxPages, HardMaxPages);

        string? token = null;
        var fetched = 0;
        var unrecognized = 0;
        var seenIds = new HashSet<string>(StringComparer.Ordinal);

        for (var page = 0; page < maxPages; page++)
        {
            ct.ThrowIfCancellationRequested();
            var url = BuildUrl(cpv, start, now, page, o.PageSize, token);
            var resp = await ctx.Http.GetAsync(url, new FetchOptions { Accept = "application/json" }, ct);
            if (!resp.IsSuccess)
                throw new ConnectorException(ConnectorFailureKind.Http, $"HTTP {resp.StatusCode}");

            var parsed = AnacPvlParser.ParsePage(resp.Body);
            fetched += parsed.RawCount;
            unrecognized += parsed.Unrecognized;
            if (parsed.Hidden > 0)
                ctx.Logger.LogInformation("ANAC PVL: {Hidden} avvisi oscurati ignorati (pagina {Page})", parsed.Hidden, page);

            foreach (var notice in parsed.Notices)
            {
                if (!seenIds.Add(notice.IdAvviso)) continue;
                if (!PassesLocationFilter(notice, o.LuogoContains)) continue;

                if (notice.Tipologia is not null && bandoTipologie.Contains(notice.Tipologia))
                    yield return MapBando(notice, o);

                if (o.EmitLeads)
                    foreach (var lead in MapLeads(notice, o, ctx.Logger))
                        yield return lead;
            }

            if (parsed.RawCount == 0) break;
            if (parsed.Count is { } total ? fetched >= total : parsed.RawCount < o.PageSize) break;
            // Nessun token = impossibile avanzare; stesso token = loop.
            if (string.IsNullOrEmpty(parsed.LastPaginationToken) || parsed.LastPaginationToken == token) break;
            token = parsed.LastPaginationToken;
        }

        // Deriva di schema: avvisi presenti ma non riconosciuti. Lanciata a fine run => Partial se e' stato emesso qualcosa.
        if (unrecognized > 0)
            throw new ConnectorException(ConnectorFailureKind.Parse,
                $"ANAC PVL: schema non riconosciuto per {unrecognized} avvisi su {fetched}");
    }

    internal static Uri BuildUrl(string escapedCpv, DateTime startUtc, DateTime endUtc, int page, int size, string? token)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder(BaseUrl)
            .Append("/api/v0/avvisi-full-text-search?cpv=").Append(escapedCpv)
            .Append("&dataPubblicazioneStart=").Append(startUtc.ToString("dd/MM/yyyy", inv))
            .Append("&dataPubblicazioneEnd=").Append(endUtc.ToString("dd/MM/yyyy", inv))
            .Append("&page=").Append(page)
            .Append("&size=").Append(size);
        if (token is not null)
            sb.Append("&direzionePaginazione=AVANTI&tokenPaginazione=").Append(Uri.EscapeDataString(token));
        return new Uri(sb.ToString());
    }

    private static bool PassesLocationFilter(PvlNotice n, IReadOnlyList<string> filters)
    {
        if (filters.Count == 0) return true;
        return n.Lotti.Any(l => filters.Any(f =>
            (l.LuogoNuts?.Contains(f, StringComparison.OrdinalIgnoreCase) ?? false)
            || (l.LuogoIstat?.Contains(f, StringComparison.OrdinalIgnoreCase) ?? false)));
    }

    internal static string PublicUrl(PvlNotice n)
    {
        var root = n.Tipologia switch
        {
            "BANDI" or "AVVISI_DI_PRE-INFORMAZIONE_INDITTIVI" => "bandi",
            "RISULTATI" or "AFFIDAMENTI_DIRETTI_SOTTO_SOGLIA" or "PREAVVISI_DI_AGGIUDICAZIONE_DIRETTA" => "esiti",
            _ => "avvisi",
        };
        return $"{BaseUrl}/{root}/{Uri.EscapeDataString(n.IdAvviso)}";
    }

    internal static BandoCandidate MapBando(PvlNotice n, AnacPvlOptions o)
    {
        var title = Truncate(n.Titolo ?? n.Descrizione ?? n.Lotti.Select(l => l.Descrizione).FirstOrDefault(d => d is not null) ?? n.IdAvviso, MaxTitleChars);
        var deadline = n.Scadenza ?? n.Lotti.Select(l => l.Termine).Where(t => t is not null).Max();
        return new BandoCandidate(
            Title: title,
            SourceUrl: PublicUrl(n),
            BodyText: BuildBody(n, title),
            ExternalId: n.IdAvviso,
            IssuerName: n.Committenti.FirstOrDefault()?.Denominazione,
            ApplicationUrl: n.DocumentiLink,
            PublishedAt: n.Pubblicazione,
            Deadline: deadline,
            Location: BuildLocation(n),
            Destinatario: o.DefaultDestinatario,
            Discipline: null,
            Role: null,
            IssuerType: "Stazione appaltante");
    }

    internal static IEnumerable<LeadCandidate> MapLeads(PvlNotice n, AnacPvlOptions o, ILogger logger)
    {
        var cig = n.Lotti.Select(l => l.Cig).FirstOrDefault(c => c is not null);
        var heading = n.Titolo ?? n.Descrizione ?? n.Lotti.Select(l => l.Descrizione).FirstOrDefault(d => d is not null);
        var description = Truncate($"{TipologiaLabel(n.Tipologia)}: {heading}", 300);
        foreach (var s in n.Committenti)
        {
            // Q9: CF di persona fisica (16 caratteri) scartato salvo opzione esplicita.
            if (!o.AllowNaturalPersons && LeadKey.IsNaturalPerson(s.CodiceFiscale))
            {
                logger.LogInformation("ANAC PVL: stazione appaltante con CF di persona fisica scartata (avviso {Id})", n.IdAvviso);
                continue;
            }
            yield return new LeadCandidate(
                Denominazione: s.Denominazione,
                CodiceFiscale: LeadKey.NormalizeCodiceFiscale(s.CodiceFiscale),
                // Il luogo dell'avviso e' il luogo di esecuzione, non la sede dell'ente: non si usa per Comune/Provincia.
                Comune: null, Provincia: null, Regione: null,
                SourceUrl: PublicUrl(n),
                Tipologia: "Stazione appaltante",
                OriginRef: $"pvl:{n.IdAvviso}",
                Signals: [new LeadSignal("GaraSpettacolo", description, cig, n.Pubblicazione)]);
        }
    }

    private static string BuildBody(PvlNotice n, string title)
    {
        var sb = new StringBuilder();
        if (n.Descrizione is not null && !string.Equals(n.Descrizione, title, StringComparison.Ordinal))
            sb.AppendLine(n.Descrizione);
        sb.AppendLine($"Tipologia avviso: {TipologiaLabel(n.Tipologia)}{(n.CodiceScheda is null ? "" : $" (scheda {n.CodiceScheda})")}");
        if (n.Tipo is "rettifica") sb.AppendLine("Rettifica di un avviso precedente.");
        if (n.Procedura is not null) sb.AppendLine($"Procedura: {n.Procedura}");
        if (n.Committenti.Count > 0)
            sb.AppendLine("Stazione appaltante: " + string.Join("; ", n.Committenti.Select(c =>
                c.CodiceFiscale is { } cf && !LeadKey.IsNaturalPerson(cf) ? $"{c.Denominazione} (CF {cf})" : c.Denominazione)));
        foreach (var l in n.Lotti.Take(MaxLottiInBody))
        {
            var parts = new List<string>();
            if (l.Cig is not null) parts.Add($"CIG {l.Cig}");
            if (l.Descrizione is not null && !string.Equals(l.Descrizione, title, StringComparison.Ordinal)) parts.Add(l.Descrizione);
            if (l.CpvLabel is not null) parts.Add($"[{l.CpvLabel}]");
            if (l.Valore is { } v) parts.Add($"importo stimato {v.ToString("0.##", CultureInfo.InvariantCulture)} EUR");
            if (parts.Count > 0) sb.AppendLine("- " + string.Join(" ", parts));
        }
        if (n.Lotti.Count > MaxLottiInBody) sb.AppendLine($"(altri {n.Lotti.Count - MaxLottiInBody} lotti)");
        if (n.DocumentiLink is not null) sb.AppendLine($"Documenti di gara: {n.DocumentiLink}");
        if (n.TedLink is not null) sb.AppendLine($"Avviso TED: {n.TedLink}");
        return Truncate(sb.ToString().TrimEnd(), MaxBodyChars);
    }

    /// <summary>"Comune (Provincia)" dai primi luoghi distinti. I valori reali sono nomi, in maiuscolo per il comune.</summary>
    private static string? BuildLocation(PvlNotice n)
    {
        var places = n.Lotti
            .Select(l => (Comune: ToTitle(l.LuogoIstat), Area: ToTitle(l.LuogoNuts)))
            .Where(p => p.Comune is not null || p.Area is not null)
            .Select(p => p.Comune is null ? p.Area!
                : p.Area is null || string.Equals(p.Comune, p.Area, StringComparison.OrdinalIgnoreCase) ? p.Comune
                : $"{p.Comune} ({p.Area})")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(3)
            .ToList();
        return places.Count == 0 ? null : string.Join(", ", places);
    }

    private static string? ToTitle(string? s) =>
        string.IsNullOrWhiteSpace(s) ? null
        : s.Any(char.IsLower) ? s
        : CultureInfo.GetCultureInfo("it-IT").TextInfo.ToTitleCase(s.ToLower(CultureInfo.GetCultureInfo("it-IT")));

    private static string TipologiaLabel(string? t) =>
        string.IsNullOrWhiteSpace(t) ? "Avviso" : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(t.Replace('_', ' ').ToLowerInvariant());

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..(max - 1)].TrimEnd() + "…";

    [GeneratedRegex(@"^\d{2,8}\*?$")]
    private static partial Regex CpvPattern();
}
