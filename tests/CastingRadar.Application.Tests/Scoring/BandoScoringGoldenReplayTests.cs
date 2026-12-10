using System.Runtime.CompilerServices;
using System.Text.Json;

namespace CastingRadar.Application.Tests.Scoring;

/// <summary>
/// Replays baseline-golden.json (generated once from the pre-refactor handler) through the scoring
/// implementation. Any difference is a failure. Only BandoScoringHarness may be adapted to new types.
/// </summary>
public class BandoScoringGoldenReplayTests
{
    private static readonly Lazy<GoldenFile> Golden = new(() => Load());

    private static GoldenFile Load([CallerFilePath] string thisFile = "")
    {
        var path = Path.Combine(Path.GetDirectoryName(thisFile)!, "baseline-golden.json");
        return JsonSerializer.Deserialize<GoldenFile>(File.ReadAllText(path), BandoScoringHarness.JsonOptions)!;
    }

    public static IEnumerable<object[]> CaseIds() => Golden.Value.Cases.Select(c => new object[] { c.Input.Id });

    [Theory]
    [MemberData(nameof(CaseIds))]
    public async Task Replay_MatchesGolden(string id)
    {
        var golden = Golden.Value.Cases.Single(c => c.Input.Id == id);
        var actual = await BandoScoringHarness.EvaluateAsync(golden.Input);
        Assert.Equal(golden.Expected, actual);
    }

    [Fact]
    public void Golden_HasAtLeast150Cases_WithUniqueIds()
    {
        var cases = Golden.Value.Cases;
        Assert.True(cases.Count >= 150, $"golden has only {cases.Count} cases");
        Assert.Equal(cases.Count, cases.Select(c => c.Input.Id).Distinct().Count());
    }

    [Fact]
    public void Golden_CoversTheRequiredOutcomes()
    {
        var expected = Golden.Value.Cases.Select(c => c.Expected).ToList();
        // Le esclusioni utente sono tag applicati in lettura (vedi Tags/SearchTagMatcherTests): l'ingestione non scarta piu' per parole escluse.
        Assert.DoesNotContain(expected, e => e.Excluded);
        Assert.Contains(expected, e => !e.Excluded && e.IsArtistic);
        Assert.Contains(expected, e => !e.Excluded && !e.IsArtistic);
        Assert.Contains(expected, e => e.Status == "Pubblicato");
        Assert.Contains(expected, e => e.Status == "Da rivedere");
        Assert.Contains(expected, e => e.Status == "Scaduto");
        Assert.Contains(expected, e => e.Confidence == 0.99m);
        Assert.Contains(expected, e => e.Confidence == 0.05m);
        Assert.Contains(expected, e => !e.Excluded && e.Role is null);
    }
}
