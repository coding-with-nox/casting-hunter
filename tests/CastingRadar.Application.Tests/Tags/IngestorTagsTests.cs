using CastingRadar.Application.Connectors;
using CastingRadar.Application.Connectors.Runtime;
using CastingRadar.Application.Interfaces;
using CastingRadar.Application.Scoring;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace CastingRadar.Application.Tests.Tags;

public class CastingIngestorTagsTests
{
    private static CastingCandidate Cand(string title, string desc = "") =>
        new(CastingCall.Create(title, desc, $"https://example.invalid/{Guid.NewGuid():N}", "Src", CastingType.Film, SourceRegion.Italy));

    private static (CastingIngestor ing, List<string> notified, Mock<ISearchTagRepository> tags) Build(params (TagMode, string)[] tagDefs)
    {
        var castings = new Mock<ICastingRepository>();
        castings.Setup(r => r.ExistsByHashAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var notified = new List<string>();
        var notif = new Mock<INotificationService>();
        notif.Setup(n => n.SendAsync(It.IsAny<CastingCall>(), It.IsAny<CancellationToken>()))
            .Callback<CastingCall, CancellationToken>((c, _) => notified.Add(c.Title)).Returns(Task.CompletedTask);
        var tags = new Mock<ISearchTagRepository>();
        tags.Setup(t => t.GetAllAsync(TagScope.Casting, It.IsAny<CancellationToken>()))
            .ReturnsAsync(tagDefs.Select(d => SearchTag.Create(TagScope.Casting, d.Item1, d.Item2)).ToList());
        return (new CastingIngestor(castings.Object, notif.Object, NullLogger<CastingIngestor>.Instance, tags.Object), notified, tags);
    }

    [Fact]
    public async Task Notifies_only_castings_passing_casting_tags_but_saves_all()
    {
        var (ing, notified, _) = Build((TagMode.Exclude, "stage"));
        ing.Begin();
        ing.Add(Cand("Casting film"));
        ing.Add(Cand("Stage estivo"));
        ing.Add(Cand("Serie TV", "per stage"));
        await ing.FlushAsync(CancellationToken.None);

        Assert.Equal(3, ing.New);
        Assert.Equal(["Casting film"], notified);
    }

    [Fact]
    public async Task Without_tags_all_are_notified()
    {
        var (ing, notified, _) = Build();
        ing.Begin();
        ing.Add(Cand("A")); ing.Add(Cand("B"));
        await ing.FlushAsync(CancellationToken.None);
        Assert.Equal(2, notified.Count);
    }

    [Fact]
    public async Task Without_tag_repository_notifies_everything()
    {
        var castings = new Mock<ICastingRepository>();
        castings.Setup(r => r.ExistsByHashAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var notif = new Mock<INotificationService>();
        var ing = new CastingIngestor(castings.Object, notif.Object, NullLogger<CastingIngestor>.Instance);
        ing.Begin(); ing.Add(Cand("A"));
        await ing.FlushAsync(CancellationToken.None);
        notif.Verify(n => n.SendAsync(It.IsAny<CastingCall>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Tag_repository_failure_falls_back_to_unfiltered_notifications()
    {
        var (ing, notified, tags) = Build();
        tags.Setup(t => t.GetAllAsync(It.IsAny<TagScope?>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("db"));
        ing.Begin(); ing.Add(Cand("A"));
        await ing.FlushAsync(CancellationToken.None);
        Assert.Equal(["A"], notified);
    }

    [Fact]
    public async Task Require_and_include_tags_gate_notifications()
    {
        var (ing, notified, _) = Build((TagMode.Require, "roma"), (TagMode.Include, "film"));
        ing.Begin();
        ing.Add(Cand("Film a Roma"));
        ing.Add(Cand("Film a Milano"));
        ing.Add(Cand("Teatro a Roma"));
        await ing.FlushAsync(CancellationToken.None);
        Assert.Equal(["Film a Roma"], notified);
    }

    [Fact]
    public async Task Cap_of_ten_applies_to_notifiable_castings_only()
    {
        var (ing, notified, _) = Build((TagMode.Exclude, "stage"));
        ing.Begin();
        for (var i = 0; i < 5; i++) ing.Add(Cand($"stage {i}"));
        for (var i = 0; i < 12; i++) ing.Add(Cand($"ok {i}"));
        await ing.FlushAsync(CancellationToken.None);
        Assert.Equal(CastingIngestor.MaxNotifications, notified.Count);
        Assert.All(notified, t => Assert.StartsWith("ok", t));
    }
}

public class BandoIngestorNoDiscardTests
{
    [Fact]
    public async Task Bando_matching_a_user_exclusion_word_is_saved_not_discarded()
    {
        var saved = new List<Bando>();
        var bandi = new Mock<IBandoRepository>();
        bandi.Setup(r => r.ExistsByHashAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        bandi.Setup(r => r.AddAsync(It.IsAny<Bando>(), It.IsAny<CancellationToken>()))
            .Callback<Bando, CancellationToken>((b, _) => saved.Add(b)).Returns(Task.CompletedTask);
        var exclusions = new Mock<IBandoKeywordExclusionRepository>();
        exclusions.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { BandoKeywordExclusion.Create("stage") });
        var evaluator = new Mock<IBandoEvaluator>();
        evaluator.Setup(e => e.Evaluate(It.IsAny<DataSource>(), It.IsAny<BandoCandidate>()))
            .Returns((DataSource _, BandoCandidate c) => new BandoEvaluation(true, c.Title, c.BodyText, "Ente", "Teatro", "Teatro", "audizione", 0.9m, "Pubblicato", true));

        var ing = new BandoIngestor(bandi.Object, exclusions.Object, evaluator.Object);
        await ing.BeginAsync(DataSource.CreateBando("S", "P1", "https://example.invalid/", 1, true), DateTime.UtcNow, CancellationToken.None);
        await ing.IngestAsync(new BandoCandidate("Audizione stage estivo", "https://example.invalid/b", "corpo"), CancellationToken.None);

        Assert.Single(saved);
        Assert.Equal(1, ing.New);
        Assert.Equal(0, ing.Skipped);
        exclusions.Verify(r => r.GetAllAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
