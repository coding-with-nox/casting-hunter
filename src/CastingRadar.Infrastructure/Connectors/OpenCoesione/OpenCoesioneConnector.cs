using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.Common;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Infrastructure.Connectors.OpenCoesione;

/// <summary>
/// WP8: OpenCoesione (design §6.8). API verificata il 2026-12-09:
/// <c>GET /it/api/progetti/?format=json&amp;tema=cultura-e-turismo&amp;territorio=toscana-regione</c> (25 progetti per pagina,
/// <c>next</c> assoluto per la pagina successiva, <c>count</c> totale). I soggetti sono <c>{denominazione, ruoli[]}</c>
/// senza codice fiscale: l'ente beneficiario e' spesso "Attuatore", il "Programmatore" e' l'ente finanziatore.
/// Produce un <see cref="LeadCandidate"/> per ente con segnale <c>ProgettoCoesione</c> (riferimento = codice locale progetto).
/// </summary>
public sealed partial class OpenCoesioneConnector : IDataSourceConnector
{
    public const string Type = "opencoesione";
    public const string SourceName = "OpenCoesione - progetti cultura";
    private const string BaseUrl = "https://opencoesione.gov.it";
    private const int HardMaxPages = 100;
    private const int DefaultMaxPages = 40;
    private const int MaxDescriptionChars = 300;

    public string ConnectorType => Type;
    public DataSourceKind Kind => DataSourceKind.Lead;
    public ConnectorOutputs Outputs => ConnectorOutputs.Lead;

    public IReadOnlyList<DataSourceSeed> Seeds { get; } =
    [
        new DataSourceSeed(
            Name: SourceName,
            Kind: DataSourceKind.Lead,
            BaseUrl: BaseUrl,
            ScheduleMode: ScheduleMode.Interval,
            IntervalMinutes: 10080,
            OptionsJson: """{"tema":"cultura-e-turismo","territorio":"toscana-regione","roles":["Beneficiario","Attuatore"],"maxPages":40}""",
            LicenseName: "CC BY 4.0",
            LicenseUrl: "https://creativecommons.org/licenses/by/4.0/deed.it",
            LicenseNotes: "Licenza dei dataset OpenCoesione come dichiarata nel catalogo dati.gov.it (verifica 2026-12-09). Attribuzione richiesta. "
                + "Licenza dell'endpoint API non dichiarata separatamente.",
            RobotsPolicy: RobotsPolicy.Respect,
            UserAgentPolicy: UserAgentPolicy.Honest,
            Region: SourceRegion.Italy,
            Regione: "Toscana",
            Category: "Lead",
            Priority: 100,
            IsOfficial: true,
            IsEnabled: true,
            // robots.txt: Crawl-delay 20 per User-agent *.
            MinDelayMs: 20000,
            Notes: "Verifica 2026-12-09: robots.txt 200, User-agent * con Crawl-delay 20 e Disallow solo su CSV e selected_facets; /it/api/ consentito. "
                + "Slug verificati: tema=cultura-e-turismo (675 progetti in Toscana), territorio=toscana-regione. "
                + "I soggetti non hanno codice fiscale: i beneficiari persone fisiche sono scartati con euristica sul nome (Q9). "
                + "llms.txt del sito raccomanda il download bulk per volumi elevati: valutare il dump CSV/Parquet se si estende il perimetro.")
    ];

    public void ValidateOptions(string? optionsJson)
    {
        var o = ConnectorOptions.Parse<OpenCoesioneOptions>(optionsJson);
        ConnectorOptions.Require(SlugPattern().IsMatch(o.Tema ?? string.Empty), "Opzione 'tema' non valida (slug minuscolo)");
        ConnectorOptions.Require(string.IsNullOrEmpty(o.Territorio) || SlugPattern().IsMatch(o.Territorio), "Opzione 'territorio' non valida (slug minuscolo)");
        ConnectorOptions.Require(o.Roles.Count > 0 && o.Roles.All(r => !string.IsNullOrWhiteSpace(r)), "Opzione 'roles' vuota o con valori vuoti");
        ConnectorOptions.RequireRange("maxPages", o.MaxPages, 1, HardMaxPages);
    }

    public async IAsyncEnumerable<ConnectorItem> FetchAsync(ConnectorContext ctx, [EnumeratorCancellation] CancellationToken ct)
    {
        ValidateOptions(ctx.Source.OptionsJson);
        var o = ctx.GetOptions<OpenCoesioneOptions>();

        var roles = new HashSet<string>(o.Roles.Select(r => r.Trim()), StringComparer.OrdinalIgnoreCase);
        var maxPages = Math.Min(o.MaxPages ?? DefaultMaxPages, HardMaxPages);
        var host = new Uri(BaseUrl).Host;
        Uri? url = BuildUrl(o);
        var unrecognized = 0;
        var seen = 0;
        var visited = new HashSet<string>(StringComparer.Ordinal);

        for (var page = 0; page < maxPages && url is not null; page++)
        {
            ct.ThrowIfCancellationRequested();
            if (!visited.Add(url.AbsoluteUri)) break;
            var resp = await ctx.Http.GetAsync(url, new FetchOptions { Accept = "application/json" }, ct);
            if (!resp.IsSuccess)
                throw new ConnectorException(ConnectorFailureKind.Http, $"HTTP {resp.StatusCode}");

            var parsed = OpenCoesioneParser.ParsePage(resp.Body);
            unrecognized += parsed.Unrecognized;
            var pageSize = parsed.Projects.Count + parsed.Unrecognized;
            seen += pageSize;

            foreach (var project in parsed.Projects)
                foreach (var lead in MapLeads(project, roles, o, ctx.Logger))
                    yield return lead;

            if (pageSize == 0) break;
            if (parsed.Count is { } total && seen >= total) break;
            url = NextUrl(parsed.Next, host);
        }

        // Deriva di schema: lanciata a fine run => Partial se e' stato emesso qualcosa.
        if (unrecognized > 0)
            throw new ConnectorException(ConnectorFailureKind.Parse,
                $"OpenCoesione: schema non riconosciuto per {unrecognized} progetti su {seen}");
    }

    internal static Uri BuildUrl(OpenCoesioneOptions o)
    {
        var url = $"{BaseUrl}/it/api/progetti/?format=json&tema={Uri.EscapeDataString(o.Tema)}";
        if (!string.IsNullOrEmpty(o.Territorio)) url += $"&territorio={Uri.EscapeDataString(o.Territorio)}";
        return new Uri(url);
    }

    /// <summary>Il link <c>next</c> e' seguito solo se resta sullo stesso host in https (nessun salto verso altri siti).</summary>
    private static Uri? NextUrl(string? next, string host) =>
        Uri.TryCreate(next, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps
            && string.Equals(u.Host, host, StringComparison.OrdinalIgnoreCase) ? u : null;

    internal static IEnumerable<LeadCandidate> MapLeads(OcProject p, HashSet<string> roles, OpenCoesioneOptions o, ILogger logger)
    {
        var sourceUrl = PublicUrl(p);
        var description = BuildDescription(p);
        foreach (var s in p.Soggetti)
        {
            if (!s.Ruoli.Any(roles.Contains)) continue;
            // Q9: i soggetti non hanno CF; euristica sul nome per scartare le persone fisiche.
            if (!o.AllowNaturalPersons && LooksLikeNaturalPerson(s.Denominazione))
            {
                logger.LogInformation("OpenCoesione: beneficiario probabile persona fisica scartato (progetto {Code})", p.Code);
                continue;
            }
            yield return new LeadCandidate(
                Denominazione: s.Denominazione,
                CodiceFiscale: null,
                // Il territorio del progetto non e' la sede dell'ente: non si usa per Comune/Provincia.
                Comune: null, Provincia: null, Regione: null,
                SourceUrl: sourceUrl,
                Tipologia: null,
                OriginRef: $"opencoesione:{p.Code}",
                Signals: [new LeadSignal("ProgettoCoesione", description, p.Code, null)]);
        }
    }

    /// <summary>L'URL API ha forma <c>/it/api/progetti/{slug}/?format=json</c>; la pagina pubblica e' <c>/it/progetti/{slug}/</c>.</summary>
    internal static string? PublicUrl(OcProject p)
    {
        if (!Uri.TryCreate(p.Url, UriKind.Absolute, out var u)) return null;
        var m = ApiPathPattern().Match(u.AbsolutePath);
        return m.Success ? $"{BaseUrl}/it/progetti/{m.Groups[1].Value}/" : null;
    }

    private static string BuildDescription(OcProject p)
    {
        var title = p.Title ?? p.Code;
        var extra = new List<string>();
        if (p.Ciclo is not null) extra.Add(p.Ciclo.Replace("Ciclo di programmazione ", "ciclo ", StringComparison.OrdinalIgnoreCase));
        if (p.Finanziamento is { } f) extra.Add($"finanziamento pubblico {f.ToString("0.##", CultureInfo.InvariantCulture)} EUR");
        if (p.Stato is not null) extra.Add(p.Stato.ToLowerInvariant());
        var text = extra.Count == 0 ? title : $"{title} ({string.Join(", ", extra)})";
        return text.Length <= MaxDescriptionChars ? text : text[..(MaxDescriptionChars - 1)].TrimEnd() + "…";
    }

    /// <summary>
    /// Euristica prudente: 2-3 parole solo alfabetiche senza alcuna parola tipica di un ente. Preferisce scartare un ente
    /// ambiguo (perdita di un lead) a esporre una persona fisica (Q9).
    /// </summary>
    internal static bool LooksLikeNaturalPerson(string denominazione)
    {
        var tokens = LeadKey.Normalize(denominazione).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length is < 2 or > 3) return false;
        if (denominazione.Any(ch => !(char.IsLetter(ch) || ch is ' ' or '\''))) return false;
        return !tokens.Any(OrgWords.Contains);
    }

    private static readonly HashSet<string> OrgWords = new(StringComparer.Ordinal)
    {
        "comune", "regione", "provincia", "citta", "metropolitana", "unione", "comunita", "ministero", "ente", "agenzia", "azienda",
        "fondazione", "associazione", "accademia", "istituto", "universita", "scuola", "liceo", "museo", "teatro", "biblioteca",
        "archivio", "parrocchia", "diocesi", "curia", "chiesa", "capitolo", "confraternita", "congregazione", "opera", "pia",
        "societa", "cooperativa", "coop", "consorzio", "srl", "spa", "snc", "sas", "sapa", "onlus", "aps", "ets", "club", "circolo",
        "gallerie", "galleria", "parco", "polo", "centro", "casa", "palazzo", "villa", "orchestra", "compagnia", "festival",
        "camera", "commercio", "soprintendenza", "direzione", "segretariato", "presidenza", "consiglio", "autorita", "arcidiocesi",
        "conservatorio", "cappella", "monastero", "convento", "abbazia", "santuario", "pieve", "ordine",
    };

    [GeneratedRegex(@"^[a-z0-9\-_]+$")]
    private static partial Regex SlugPattern();

    [GeneratedRegex(@"/api/progetti/([^/]+)/?$", RegexOptions.IgnoreCase)]
    private static partial Regex ApiPathPattern();
}
