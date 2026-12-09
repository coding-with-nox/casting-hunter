using System.Text.Json;
using CastingRadar.Application.Interfaces;
using CastingRadar.Application.UseCases.ScrapeBandiPhaseOne;
using CastingRadar.Domain.Entities;
using Microsoft.Extensions.Logging;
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
/// Runs the CURRENT ScrapeBandiPhaseOneHandler on a single input with fake repositories/scraper.
/// Shared by the generator and the replay tests. When the scoring is refactored, only this
/// harness is adapted to the new types; the golden data file never changes.
/// </summary>
internal static class BandoScoringHarness
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static async Task<GoldenExpected> EvaluateAsync(GoldenInput input)
    {
        var source = DataSource.CreateBando("GoldenSource", "P1 Golden", "https://example.invalid/", 1, input.IsOfficial);

        DateTime? deadline = input.DeadlineOffsetDays is { } d ? DateTime.UtcNow.Date.AddDays(d) : null;
        var item = new ScrapedBandoItem(input.Title, "https://example.invalid/item", input.Body, Deadline: deadline);

        var scraper = new Mock<IBandoScraperStrategy>();
        scraper.SetupGet(s => s.SourceName).Returns(source.Name);
        scraper.Setup(s => s.ScrapeAsync(It.IsAny<DataSource>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BandoScrapeSourceResult.Ok([item]));

        var sources = new Mock<IBandoSourceRepository>();
        sources.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DataSource> { source });

        var saved = new List<Bando>();
        var bandi = new Mock<IBandoRepository>();
        bandi.Setup(r => r.ExistsByHashAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        bandi.Setup(r => r.AddAsync(It.IsAny<Bando>(), It.IsAny<CancellationToken>()))
            .Callback<Bando, CancellationToken>((b, _) => saved.Add(b))
            .Returns(Task.CompletedTask);

        var exclusions = new Mock<IBandoKeywordExclusionRepository>();
        exclusions.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(input.UserExclusions.Select(BandoKeywordExclusion.Create).ToList());

        var handler = new ScrapeBandiPhaseOneHandler(
            [scraper.Object],
            bandi.Object,
            sources.Object,
            Mock.Of<ILogger<ScrapeBandiPhaseOneHandler>>(),
            null,
            exclusions.Object);

        var result = await handler.HandleAsync();

        if (saved.Count == 0)
        {
            return new GoldenExpected(true, false, null, null, null, null);
        }

        var bando = saved.Single();
        return new GoldenExpected(false, result.TotalEligible == 1, bando.Role, bando.Discipline, bando.ConfidenceScore, bando.Status);
    }
}
