using System.Text.Json;
using System.Runtime.CompilerServices;
using CastingRadar.Application.Connectors;
using CastingRadar.Application.Connectors.Runtime;
using CastingRadar.Application.Interfaces;
using CastingRadar.Application.Scoring;
using CastingRadar.Domain.Entities;
using Moq;

namespace CastingRadar.Application.Tests.Scoring;

/// <summary>Input of a golden case. Deadline is expressed as day offset from today (UTC) because the
/// current handler reads DateTime.UtcNow (no injectable clock yet).</summary>
public sealed record GoldenInput(
    string Id,
    string Title,
    string Body,
    bool IsOfficial,
    int? DeadlineOffsetDays,
    string[] UserExclusions);

public sealed record GoldenExpected(
    bool Excluded,
    bool IsArtistic,
    string? Role,
    string? Discipline,
    decimal? Confidence,
    string? Status);

public sealed record GoldenCase(GoldenInput Input, GoldenExpected Expected);

public sealed record GoldenFile(string Note, List<GoldenCase> Cases);

/// <summary>
/// Runs the configurable scoring pipeline (BandoIngestor + BandoEvaluator + BandoScorer with the baseline profile from
/// src/CastingRadar.Infrastructure/Scoring/bando-scoring.baseline.json) on a single input with fake repositories.
/// Shared by the generator and the replay tests. Only this harness is adapted to new types; the golden data file never changes.
/// </summary>
internal static class BandoScoringHarness
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static readonly Lazy<BandoScoringCatalog> Catalog = new(() => LoadCatalog());

    private static BandoScoringCatalog LoadCatalog([CallerFilePath] string thisFile = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(thisFile)!);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CastingRadar.slnx"))) dir = dir.Parent;
        var path = Path.Combine(dir!.FullName, "src", "CastingRadar.Infrastructure", "Scoring", "bando-scoring.baseline.json");
        return BandoScoringCatalog.FromJson(File.ReadAllText(path)).Validate();
    }

    public static async Task<GoldenExpected> EvaluateAsync(GoldenInput input)
    {
        var source = DataSource.CreateBando("GoldenSource", "P1 Golden", "https://example.invalid/", 1, input.IsOfficial);

        var clock = TimeProvider.System;
        DateTime? deadline = input.DeadlineOffsetDays is { } d ? clock.GetUtcNow().UtcDateTime.Date.AddDays(d) : null;
        // La pipeline scarta i titoli vuoti (il handler storico no): un segnaposto neutro non cambia lo scoring.
        var candidate = new BandoCandidate(string.IsNullOrWhiteSpace(input.Title) ? "-" : input.Title, "https://example.invalid/item", input.Body, Deadline: deadline);

        var saved = new List<Bando>();
        var bandi = new Mock<IBandoRepository>();
        bandi.Setup(r => r.ExistsByHashAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        bandi.Setup(r => r.AddAsync(It.IsAny<Bando>(), It.IsAny<CancellationToken>()))
            .Callback<Bando, CancellationToken>((b, _) => saved.Add(b))
            .Returns(Task.CompletedTask);

        var exclusions = new Mock<IBandoKeywordExclusionRepository>();
        exclusions.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(input.UserExclusions.Select(BandoKeywordExclusion.Create).ToList());

        var evaluator = new BandoEvaluator(new BandoScorer(Catalog.Value, clock));
        var ingestor = new BandoIngestor(bandi.Object, exclusions.Object, evaluator);
        await ingestor.BeginAsync(source, clock.GetUtcNow().UtcDateTime, CancellationToken.None);
        await ingestor.IngestAsync(candidate, CancellationToken.None);

        if (saved.Count == 0)
        {
            return new GoldenExpected(true, false, null, null, null, null);
        }

        var bando = saved.Single();
        return new GoldenExpected(false, ingestor.Eligible == 1, bando.Role, bando.Discipline, bando.ConfidenceScore, bando.Status);
    }
}
