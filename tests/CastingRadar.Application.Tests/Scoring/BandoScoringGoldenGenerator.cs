using System.Runtime.CompilerServices;
using System.Text.Json;

namespace CastingRadar.Application.Tests.Scoring;

/// <summary>
/// One-shot generator of Scoring/baseline-golden.json from the CURRENT ScrapeBandiPhaseOneHandler.
/// It is skipped by default and never runs in CI. To (re)generate on demand:
///   1. remove the Skip argument locally (do NOT commit that change);
///   2. set env var BANDO_GOLDEN_GENERATE=1 (and BANDO_GOLDEN_OVERWRITE=1 if the file already exists);
///   3. run: dotnet test --filter BandoScoringGoldenGenerator
/// The golden is immutable by policy (connectors-design.md section 4.2): regenerate only from the
/// pre-refactor code.
/// The keyword lists below are intentionally duplicated from the handler (independent source).
/// </summary>
public class BandoScoringGoldenGenerator
{
    private static readonly string[] High =
    [
        "audizione", "audizioni", "casting", "attore", "attrice", "artista del coro", "orchestra", "cantante",
        "danzatore", "danzatrice", "ballerino", "ballerina", "performer", "maestro collaboratore",
        "strumentista", "actor", "actress", "dancer"
    ];

    private static readonly string[] Medium =
    [
        "coro", "musicista", "soprano", "tenore", "baritono", "danza", "mimo", "regista", "scuola per attori",
        "selezione artistica", "violino", "viola", "violoncello", "contrabbasso", "flauto", "oboe", "clarinetto",
        "fagotto", "corno", "tromba", "trombone", "arpa", "percussioni", "teatro", "singer", "musician", "choir"
    ];

    private static readonly string[] Penalty =
    [
        "amministrativo", "amministrativa", "contabile", "ragioneria", "biglietteria", "segreteria", "portierato",
        "custode", "manutenzione", "fonico", "tecnico luci", "macchinista", "sarta", "truccatore", "parrucchiere"
    ];

    private static readonly string[] Hard =
    [
        "fornitura", "forniture", "appalto", "appalti", "gara", "gare", "ict", "informatico", "developer", "hr",
        "risorse umane", "software", "sistemista"
    ];

    [Fact(Skip = "On-demand generator of baseline-golden.json. See class summary. Never regenerate after the refactor starts.")]
    public async Task Generate_BaselineGolden_FromCurrentImplementation()
    {
        Assert.Equal("1", Environment.GetEnvironmentVariable("BANDO_GOLDEN_GENERATE"));

        var path = GoldenPath();
        if (File.Exists(path) && Environment.GetEnvironmentVariable("BANDO_GOLDEN_OVERWRITE") != "1")
        {
            throw new InvalidOperationException($"{path} already exists. The golden is immutable; set BANDO_GOLDEN_OVERWRITE=1 only if you are sure.");
        }

        var cases = new List<GoldenCase>();
        foreach (var input in BuildCorpus())
        {
            cases.Add(new GoldenCase(input, await BandoScoringHarness.EvaluateAsync(input)));
        }

        var file = new GoldenFile(
            "Generated once from the pre-refactor ScrapeBandiPhaseOneHandler (WP-T0). Immutable. Deadline offsets are days from today (UTC).",
            cases);
        File.WriteAllText(path, JsonSerializer.Serialize(file, BandoScoringHarness.JsonOptions));
    }

    private static string GoldenPath([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "baseline-golden.json");

    private static List<GoldenInput> BuildCorpus()
    {
        var list = new List<GoldenInput>();
        void Add(string group, string title, string body = "", bool official = true, int? offset = null, params string[] excl) =>
            list.Add(new GoldenInput($"{list.Count + 1:D3}-{group}", title, body, official, offset, excl));

        // 1. Every high keyword, official/no deadline and non-official/future deadline
        foreach (var k in High) Add("high", $"Avviso: {k}");
        foreach (var k in High) Add("high-nonofficial", $"Avviso {k}", "Informazioni generali", false, 30);

        // 2. Every medium keyword alone
        foreach (var k in Medium) Add("medium", $"Comunicazione {k}");

        // 3. Every penalty keyword alone and combined with a strong artistic signal
        foreach (var k in Penalty) Add("penalty-alone", $"Avviso {k}");
        foreach (var k in Penalty) Add("penalty-with-high", $"Audizione attore {k}");

        // 4. Every hard-excluded keyword in an otherwise strongly artistic text
        foreach (var k in Hard) Add("hard", $"Audizione attore orchestra {k}", "Concorso per il teatro", true, 20);

        // 5. Known substring matches (F7) and other accidental ordinal matches
        string[] substrings =
        [
            "garanzia giovani per attori", "predictions of the casting", "dictionary for actor", "strict audition",
            "chrono selezione cantante", "three actors wanted", "through the choir", "gareggiare orchestra",
            "ictus teatro attore", "hrdcom casting", "coroner and actor", "decoro del teatro attore",
            "scorrere audizione", "violation of rules actor", "violino viola", "mimosa festival casting",
            "cornovaglia tour casting", "ARPA Lombardia casting", "ballottaggio casting", "musical con attore",
            "orchestrale audizione", "danzatore danzatrice", "teatrino attrice", "tromboncino tromba",
            "softwareless attore", "sistemistico actor", "forniture di scena per attore", "informatica per attore",
            "risorse umane e artistiche attore", "appaltatore attore"
        ];
        foreach (var s in substrings) Add("substring", s);

        // 6. InferRole order: first keyword in dictionary order (high then medium), not in text order
        (string, string)[] pairs =
        [
            ("coro", "audizione"), ("teatro", "viola"), ("viola", "violino"), ("actor", "casting"),
            ("danza", "orchestra"), ("regista", "cantante"), ("arpa", "tromba"), ("trombone", "tromba"),
            ("artista del coro", "coro"), ("choir", "singer"), ("selezione artistica", "teatro"), ("mimo", "performer")
        ];
        foreach (var (a, b) in pairs)
        {
            Add("role-order", $"{a} {b}");
            Add("role-order-rev", $"{b} {a}");
        }

        // 7. Threshold 0.10 on IsArtistic (exact 0.10 and just below/above)
        Add("threshold", "coro");                                  // 0.09 -> not artistic
        Add("threshold", "coro e teatro");                         // 0.15
        Add("threshold", "arpa");                                  // 0.06
        Add("threshold", "arpa tromba");                           // 0.12
        Add("threshold", "attore teatro sarta");                   // 0.18+0.06-0.14 = 0.10 exactly
        Add("threshold", "attore sarta");                          // 0.04
        Add("threshold", "audizione segreteria");                  // 0.00
        Add("threshold", "cantante teatro truccatore");            // 0.16+0.06-0.14 = 0.08
        Add("threshold", "orchestra contabile");                   // -0.02
        Add("threshold", "attore audizione casting ragioneria");   // 0.54-0.22 = 0.32

        // 8. Concorso / selezione bonus
        Add("concorso", "concorso attore");
        Add("concorso", "selezione attore");
        Add("concorso", "selezione artistica");
        Add("concorso", "Concorso pubblico", "per esami", true);
        Add("concorso", "concorso", "", false);
        Add("concorso", "selezionare attore");

        // 9. Deadlines: past / today / future / absent, official or not, strong text
        foreach (var official in new[] { true, false })
        {
            foreach (int? offset in new int?[] { null, -400, -1, 0, 1, 30, 4000 })
            {
                Add("deadline", "Concorso attore teatro", "Selezione per orchestra", official, offset);
            }
        }

        // 10. Clamp (upper 0.99, lower 0.05)
        Add("clamp-max", string.Join(' ', High), string.Join(' ', Medium) + " concorso selezione", true, 90);
        Add("clamp-max", string.Join(' ', High.Take(8)), "concorso", true, 90);
        Add("clamp-min", string.Join(' ', Penalty), string.Join(' ', Hard), false);
        Add("clamp-min", "fornitura software", "", false);

        // 11. User exclusions (substring, case-insensitive text, no effect, whitespace)
        Add("exclusion", "Audizione attore stage estivo", "", true, 10, "stage");
        Add("exclusion", "Audizione attore STAGE estivo", "", true, 10, "stage");
        Add("exclusion", "Audizione attore", "per volontari", true, 10, "volontari");
        Add("exclusion", "Audizione attore", "per volontari", true, 10, "tirocinio");
        Add("exclusion", "Audizione attore", "per volontari", true, 10, "tirocinio", "volon");
        Add("exclusion", "Casting attrice tirocinante", "", true, null, "tirocin");
        Add("exclusion", "Fornitura software", "", true, null, "software");
        Add("exclusion", "Audizione   attore\n\nstage", "", true, null, "attore stage");

        // 12. Case, whitespace, language, empty body
        Add("misc", "AUDIZIONE ATTORE");
        Add("misc", "  Audizione \t\n  Attore  ", "  Teatro   ");
        Add("misc", "Open call for actors", "Deadline: 12 January 2027", false);
        Add("misc", "Dancer wanted", "The singer and the musician join the choir", false, 5);
        Add("misc", "Avviso generico", "");
        Add("misc", "", "audizione attore");
        Add("misc", "Mostra fotografica", "Nessun segnale artistico", true, 10);
        Add("misc", "Bando", "Ballo liscio e danza", true, -5);

        // 13. Seeded random combinations over all pools (deterministic corpus, frozen in the JSON)
        var rnd = new Random(20260209);
        var pools = new[] { High, Medium, Penalty, Hard };
        for (var i = 0; i < 70; i++)
        {
            var words = new List<string>();
            var n = rnd.Next(1, 6);
            for (var j = 0; j < n; j++)
            {
                // Hard-excluded words are rarer
                var pool = rnd.Next(10) switch { < 4 => pools[0], < 8 => pools[1], 8 => pools[2], _ => rnd.Next(4) == 0 ? pools[3] : pools[1] };
                words.Add(pool[rnd.Next(pool.Length)]);
            }

            var title = string.Join(' ', words.Take(Math.Max(1, n / 2)));
            var body = string.Join(' ', words.Skip(Math.Max(1, n / 2)));
            if (rnd.Next(4) == 0) body += " concorso";
            int? offset = rnd.Next(4) switch { 0 => null, 1 => -30, 2 => 15, _ => 365 };
            Add("random", title, body, rnd.Next(2) == 0, offset);
        }

        return list;
    }
}
