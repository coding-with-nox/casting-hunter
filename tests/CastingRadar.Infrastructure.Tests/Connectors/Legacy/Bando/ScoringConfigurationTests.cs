using CastingRadar.Application.Scoring;
using CastingRadar.Infrastructure.Scoring;
using Microsoft.Extensions.Configuration;

namespace CastingRadar.Infrastructure.Tests.Connectors.Legacy.Bando;

public class ScoringConfigurationTests
{
    private static readonly string[] Removed = ["fornitura", "forniture", "appalto", "appalti", "gara", "gare"];

    [Fact]
    public void Baseline_IsEmbeddedWithOriginalCountsAndFirstLastKeys()
    {
        var p = ScoringConfiguration.LoadEmbedded().Validate().Get("baseline");
        Assert.Equal(18, p.HighSignal.Count);
        Assert.Equal(27, p.MediumSignal.Count);
        Assert.Equal(15, p.ReviewPenalty.Count);
        Assert.Equal(13, p.HardExcluded.Count);
        Assert.Equal("audizione", p.HighSignal[0].Keyword);
        Assert.Equal("dancer", p.HighSignal[^1].Keyword);
        Assert.Equal("coro", p.MediumSignal[0].Keyword);
        Assert.Equal("fornitura", p.HardExcluded[0]);
        Assert.Equal(0.10m, p.ArtisticMinScore);
        Assert.Equal(0.78m, p.PublishedMinConfidence);
        Assert.Null(p.DefaultDestinatario);
    }

    [Fact]
    public void Opportunity_DropsTenderWordsFromHardExcluded_AndTargetsCompagnia()
    {
        var catalog = ScoringConfiguration.LoadEmbedded();
        var baseline = catalog.Get("baseline");
        var opp = catalog.Get("opportunity");
        Assert.Empty(opp.HardExcluded.Intersect(Removed));
        Assert.Equal(baseline.HardExcluded.Except(Removed), opp.HardExcluded);
        Assert.Equal("Compagnia", opp.DefaultDestinatario);
        Assert.Equal(baseline.HighSignal.Select(k => (k.Keyword, k.Weight)), opp.HighSignal.Select(k => (k.Keyword, k.Weight)));
    }

    [Fact]
    public void OpportunityProfile_ScoresTenderForSpectacle_ButBaselineExcludesIt()
    {
        var scorer = new BandoScorer(ScoringConfiguration.LoadEmbedded(), TimeProvider.System);
        var input = new BandoScoringInput("Gara per spettacolo teatrale con attori e orchestra", "", true, null, null);
        Assert.False(scorer.Score(input).IsArtistic);
        Assert.True(scorer.Score(input with { ProfileName = "opportunity" }).IsArtistic);
    }

    [Fact]
    public void ConfigurationOverride_ReplacesOnlyTheNamedProfile()
    {
        var overridden = ScoringConfiguration.LoadEmbedded().Get("baseline");
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["CastingRadar:BandoScoring:Profiles:custom:HighSignal:0:Keyword"] = "tango",
            ["CastingRadar:BandoScoring:Profiles:custom:HighSignal:0:Weight"] = "0.5",
            ["CastingRadar:BandoScoring:Profiles:custom:MediumSignal:0:Keyword"] = "x",
            ["CastingRadar:BandoScoring:Profiles:custom:MediumSignal:0:Weight"] = "0.1",
            ["CastingRadar:BandoScoring:Profiles:custom:ReviewPenalty:0:Keyword"] = "y",
            ["CastingRadar:BandoScoring:Profiles:custom:ReviewPenalty:0:Weight"] = "0.1",
            ["CastingRadar:BandoScoring:Profiles:custom:HardExcluded:0"] = "z",
            ["CastingRadar:BandoScoring:Profiles:custom:ConcorsoKeywords:0"] = "concorso",
            ["CastingRadar:BandoScoring:Profiles:custom:CuratedTitleKeywords:0"] = "bando",
            ["CastingRadar:BandoScoring:Profiles:custom:EnglishCuratedKeywords:0"] = "call",
            ["CastingRadar:BandoScoring:Profiles:custom:ArtisticMinScore"] = "0.2",
            ["CastingRadar:BandoScoring:Profiles:custom:BaseOfficial"] = "0.5",
            ["CastingRadar:BandoScoring:Profiles:custom:BaseNonOfficial"] = "0.3",
            ["CastingRadar:BandoScoring:Profiles:custom:ConcorsoBonus"] = "0.1",
            ["CastingRadar:BandoScoring:Profiles:custom:RoleBonus"] = "0.05",
            ["CastingRadar:BandoScoring:Profiles:custom:DisciplineBonus"] = "0.04",
            ["CastingRadar:BandoScoring:Profiles:custom:DeadlineBonus"] = "0.03",
            ["CastingRadar:BandoScoring:Profiles:custom:HardExcludedPenalty"] = "0.6",
            ["CastingRadar:BandoScoring:Profiles:custom:ClampMin"] = "0.05",
            ["CastingRadar:BandoScoring:Profiles:custom:ClampMax"] = "0.99",
            ["CastingRadar:BandoScoring:Profiles:custom:PublishedMinConfidence"] = "0.8",
        }).Build();

        var catalog = ScoringConfiguration.Load(cfg);

        Assert.Equal("tango", catalog.Get("custom").HighSignal.Single().Keyword);
        Assert.Equal(0.5m, catalog.Get("custom").HighSignal.Single().Weight);
        Assert.Equal(overridden.HighSignal.Count, catalog.Get("baseline").HighSignal.Count);
    }

    [Fact]
    public void MissingBaseline_FailsWithClearMessage()
    {
        var catalog = new BandoScoringCatalog();
        var ex = Assert.Throws<InvalidOperationException>(() => catalog.Validate());
        Assert.Contains("baseline", ex.Message);
    }

    [Fact]
    public void UnknownProfile_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => ScoringConfiguration.LoadEmbedded().Get("nope"));
    }

    [Fact]
    public void ScoringCode_ContainsNoScoringNumbers()
    {
        // Nessun peso/soglia nel codice: i file di scoring (Application/Scoring, Infrastructure/Scoring) non hanno decimali letterali.
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "CastingRadar.slnx"))) root = root.Parent;
        Assert.NotNull(root);
        var files = Directory.GetFiles(Path.Combine(root!.FullName, "src", "CastingRadar.Application", "Scoring"), "*.cs")
            .Concat(Directory.GetFiles(Path.Combine(root.FullName, "src", "CastingRadar.Infrastructure", "Scoring"), "*.cs"));
        var literal = new System.Text.RegularExpressions.Regex(@"(?<![\w.])\d+\.\d+m?\b");
        foreach (var f in files)
        {
            var code = string.Join('\n', File.ReadAllLines(f).Where(l => !l.TrimStart().StartsWith("///") && !l.TrimStart().StartsWith("//")));
            Assert.False(literal.IsMatch(code), $"Numero di scoring nel codice: {f}");
        }
    }
}
