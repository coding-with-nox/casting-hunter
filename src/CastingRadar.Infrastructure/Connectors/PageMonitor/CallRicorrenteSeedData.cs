using System.Text.RegularExpressions;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Infrastructure.Connectors.PageMonitor;

/// <summary>Riga della tabella B di docs/specs/2026-12-08-fonti-dati-ricerca.md (una per nome di call).</summary>
public sealed record CallSeed(
    string Name, string Category, string ApertureText, string? Url, string AdattaA, string? MonitorName = null);

/// <summary>Esito della verifica manuale dell'URL (2026-12-09), riportato in DataSource.Notes.</summary>
internal sealed record MonitorSource(
    string Name, string Url, string Check, string? Regione = null, SourceRegion Region = SourceRegion.Italy,
    bool Enabled = true);

/// <summary>
/// Dati seed del registro delle call ricorrenti (design §6.10): 22 call dalla tabella B e le fonti PageMonitor.
/// Nessuna data, importo o contatto inventato: i mesi derivano solo dal testo della ricerca (ApertureParser),
/// "Adatta a" dal testo originale; Reliability=DaVerificare, VerifiedAt=null.
/// </summary>
public static class CallRicorrenteSeedData
{
    public const string Origin = "ricerca 2026-12-08, tabella B";
    public const string MonitorPrefix = "Monitor - ";

    private const string RegionePortal = MonitorPrefix + "Portale bandi Regione Toscana";
    private const string Siae = MonitorPrefix + "SIAE Per Chi Crea";
    private const string Sonar = MonitorPrefix + "ilsonar.it (elenco bandi)";

    private const string Ok = "Verifica 2026-12-09: HTTP 200, robots.txt raggiungibile senza Disallow globale.";

    public static IReadOnlyList<CallSeed> Calls { get; } =
    [
        new("Fondazione CR Firenze — Spettacolo dal vivo", "contributo", "feb→mar", "https://fondazionecrfirenze.it", "entrambe"),
        new("Regione Toscana — produzione spettacolo dal vivo", "contributo", "feb→apr", "https://www.regione.toscana.it", "entrambe", RegionePortal),
        new("Estate Fiorentina (Comune di Firenze)", "rassegna", "mar→apr", "https://www.comune.fi.it", "Penelope"),
        new("Inventaria — Festa del Teatro Off", "premio/rassegna", "mar (stima)", null, "entrambe"),
        new("Direction Under 30", "premio", "mar-apr (stima)", "https://www.teatrosocialegualtieri.it/direction-under-30/", "Le mani (under 30)"),
        new("Prato Estate", "rassegna", "primavera", "https://www.pratoestate.it", "Penelope"),
        new("Autunno Fiorentino — periferie", "rassegna/contributo", "mag-giu", "https://amministrazionetrasparente.comune.firenze.it", "Penelope"),
        new("In-Box prosa", "distribuzione", "lug (anni alterni)", "https://www.inboxproject.it/", "Le mani"),
        new("Torino Fringe", "festival", "estate→ott", "https://www.tofringe.it", "entrambe"),
        new("Premio Scenario", "premio", "ago→ott", "https://www.associazionescenario.it", "nuovo progetto under 35"),
        new("SIAE/MiC Per Chi Crea", "contributo", "set→ott", "https://www.perchicrea.it", "under 35", Siae),
        new("Teatri Riflessi", "festival (corti)", "set→ott", "https://www.iterculture.eu", "entrambe"),
        new("L'Italia dei Visionari (Kilowatt)", "festival", "ott→nov", "https://www.ilsonar.it/infobandi.php?bando=visionari", "entrambe"),
        new("Culture Moves Europe", "mobilità", "ott→apr", "https://culture.ec.europa.eu/culture-moves-europe", "entrambe"),
        new("FringeMI", "festival", "ott-nov (stima)", "https://www.fringemi.com", "entrambe"),
        new("FNSV Progetti speciali (MiC)", "contributo", "nov→dic", "https://cultura.gov.it", "nuova produzione"),
        // Riga raggruppata "triennale": nessun URL nella ricerca.
        new("Residenze artistiche Regione Toscana", "residenza/contributo", "triennale", null, "indiretto"),
        new("Boarding Pass Plus", "residenza/contributo", "triennale", null, "indiretto"),
        new("FNSV under 35", "residenza/contributo", "triennale", null, "indiretto"),
        // Riga raggruppata "n.d.": URL comune https://www.ilsonar.it.
        new("Toscana Terra Accogliente (RAT+FTS)", "residenza/premio", "n.d.", "https://www.ilsonar.it", "entrambe", Sonar),
        new("Bottom-Up (Umbria)", "residenza/premio", "n.d.", "https://www.ilsonar.it", "entrambe", Sonar),
        new("Premio Tuttoteatro", "residenza/premio", "n.d.", "https://www.ilsonar.it", "entrambe", Sonar),
    ];

    /// <summary>Pagine monitorate. Gli URL dei portali senza URL specifico sono le pagine elenco bandi verificate (Q11).</summary>
    internal static IReadOnlyList<MonitorSource> Monitors { get; } =
    [
        new(RegionePortal, "https://www.regione.toscana.it/bandi-aperti",
            "Verifica 2026-12-09: HTTP 200 (pagina elenco bandi aperti; la home della call e' https://www.regione.toscana.it), robots.txt raggiungibile senza Disallow globale.",
            Regione: "Toscana"),
        new(MonitorPrefix + "MiC - DG Spettacolo", "https://spettacolo.cultura.gov.it/", Ok + " URL gia' presente nei seed delle fonti bandi."),
        new(Siae, "https://www.perchicrea.it/bandi/",
            "Verifica 2026-12-09: HTTP 200 (pagina elenco bandi; la home della call e' https://www.perchicrea.it), robots.txt raggiungibile senza Disallow globale."),
        new(Sonar, "https://www.ilsonar.it/infobandi.php",
            "Verifica 2026-12-09: HTTP 200 (elenco bandi ilsonar.it, condiviso da 3 call), robots.txt raggiungibile senza Disallow globale."),
        new(MonitorPrefix + "Fondazione CR Firenze — Spettacolo dal vivo", "https://fondazionecrfirenze.it", Ok, "Toscana"),
        new(MonitorPrefix + "Estate Fiorentina (Comune di Firenze)", "https://www.comune.fi.it",
            "Verifica 2026-12-09: HTTP 200 dopo redirect a https://www.comune.firenze.it/, robots.txt raggiungibile senza Disallow globale.", "Toscana"),
        new(MonitorPrefix + "Direction Under 30", "https://www.teatrosocialegualtieri.it/direction-under-30/", Ok),
        new(MonitorPrefix + "Prato Estate", "https://www.pratoestate.it",
            "Verifica 2026-12-09: https://www.pratoestate.it NON risponde (connessione fallita); http:// reindirizza a https://tempolibero.comune.prato.it/. " +
            "Fonte disattivata: riverificare l'URL ufficiale prima di riattivarla.", "Toscana", Enabled: false),
        new(MonitorPrefix + "Autunno Fiorentino — periferie", "https://amministrazionetrasparente.comune.firenze.it", Ok, "Toscana"),
        new(MonitorPrefix + "In-Box prosa", "https://www.inboxproject.it/",
            "Verifica 2026-12-09: HTTP 200 dopo redirect a https://www.inboxproject.it/wp/, robots.txt raggiungibile senza Disallow globale."),
        new(MonitorPrefix + "Torino Fringe", "https://www.tofringe.it", Ok),
        new(MonitorPrefix + "Premio Scenario", "https://www.associazionescenario.it", Ok),
        new(MonitorPrefix + "Teatri Riflessi", "https://www.iterculture.eu", Ok),
        new(MonitorPrefix + "L'Italia dei Visionari (Kilowatt)", "https://www.ilsonar.it/infobandi.php?bando=visionari", Ok),
        new(MonitorPrefix + "Culture Moves Europe", "https://culture.ec.europa.eu/culture-moves-europe", Ok, Region: SourceRegion.Europe),
        new(MonitorPrefix + "FringeMI", "https://www.fringemi.com",
            "Verifica 2026-12-09: HTTP 200; robots.txt con direttive Disallow: / per alcuni user agent (non verificato per l'UA onesto): " +
            "il fetcher rispetta robots.txt, se bloccata la fonte risulta Blocked."),
        new(MonitorPrefix + "FNSV Progetti speciali (MiC)", "https://cultura.gov.it", Ok),
    ];

    private const string HomeNote = " L'URL e' una home page: la rilevazione sara' rumorosa, sostituire con la pagina dei bandi (da individuare).";

    private static readonly Lazy<IReadOnlyList<DataSourceSeed>> SeedsLazy = new(() =>
        Monitors.Select(m => new DataSourceSeed(
            m.Name, DataSourceKind.PageMonitor, m.Url,
            ScheduleMode.Interval, IntervalMinutes: 10080,
            LicenseName: "n.d.",
            LicenseNotes: "n.d.: si memorizza solo l'hash del testo della pagina, nessun contenuto ripubblicato.",
            Region: m.Region, Regione: m.Regione, Category: "Call ricorrenti", Priority: 200, IsOfficial: true,
            IsEnabled: m.Enabled,
            Notes: m.Check + (IsHomePage(m.Url) ? HomeNote : string.Empty))).ToList());

    /// <summary>Fonti PageMonitor (settimanali, UA onesto, robots rispettato) per il seeder generico.</summary>
    public static IReadOnlyList<DataSourceSeed> MonitorSeeds => SeedsLazy.Value;

    /// <summary>Nome della fonte PageMonitor di una call, null se la call non ha URL.</summary>
    public static string? MonitorNameFor(CallSeed c) =>
        c.Url is null ? null : c.MonitorName ?? MonitorPrefix + c.Name;

    public static CallRicorrente ToEntity(CallSeed c)
    {
        var a = ApertureParser.Parse(c.ApertureText);
        return CallRicorrente.Create(
            c.Name, c.Category, c.ApertureText, a.Recurrence, a.IsEstimate, a.FromMonth, a.ToMonth,
            c.Url, ApertureParser.ParseTarget(c.AdattaA), c.AdattaA, notes: null, origin: Origin);
    }

    private static bool IsHomePage(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && u.AbsolutePath == "/" && string.IsNullOrEmpty(u.Query);
}

/// <summary>Mappatura dei testi della tabella B ("Apertura tipica", "Adatta a") verso i campi tipizzati.</summary>
public static partial class ApertureParser
{
    public sealed record Aperture(int? FromMonth, int? ToMonth, Ricorrenza Recurrence, bool IsEstimate);

    private static readonly string[] Months = ["gen", "feb", "mar", "apr", "mag", "giu", "lug", "ago", "set", "ott", "nov", "dic"];

    /// <summary>Mesi solo se il testo inizia con mesi nominati ("feb→mar", "mar-apr (stima)", "lug (anni alterni)").</summary>
    public static Aperture Parse(string? text)
    {
        var t = (text ?? string.Empty).Trim().ToLowerInvariant();
        var estimate = t.Contains("(stima)");
        var recurrence = t.Contains("anni alterni") ? Ricorrenza.AnniAlterni
            : t.Contains("triennale") ? Ricorrenza.Triennale
            : t.StartsWith("n.d", StringComparison.Ordinal) || t.Length == 0 ? Ricorrenza.NonDefinita
            : Ricorrenza.Annuale;

        int? from = null, to = null;
        var m = MonthRange().Match(t);
        if (m.Success)
        {
            from = Array.IndexOf(Months, m.Groups["a"].Value) + 1;
            to = m.Groups["b"].Success ? Array.IndexOf(Months, m.Groups["b"].Value) + 1 : from;
        }
        return new Aperture(from, to, recurrence, estimate);
    }

    /// <summary>"entrambe" = Entrambi; "Penelope"; "Le mani..." = LeMani; altri testi = NonSpecificato.</summary>
    public static ProgettoTarget ParseTarget(string? text)
    {
        var t = (text ?? string.Empty).Trim().ToLowerInvariant();
        if (t.StartsWith("entrambe", StringComparison.Ordinal)) return ProgettoTarget.Entrambi;
        if (t.StartsWith("penelope", StringComparison.Ordinal)) return ProgettoTarget.Penelope;
        if (t.StartsWith("le mani", StringComparison.Ordinal)) return ProgettoTarget.LeMani;
        return ProgettoTarget.NonSpecificato;
    }

    [GeneratedRegex(@"^(?<a>gen|feb|mar|apr|mag|giu|lug|ago|set|ott|nov|dic)(?:\s*[→\-–]\s*(?<b>gen|feb|mar|apr|mag|giu|lug|ago|set|ott|nov|dic))?(?![a-z])")]
    private static partial Regex MonthRange();
}
