using CastingRadar.Domain.Entities;

namespace CastingRadar.Domain.Tests;

public class BandoTests
{
    [Fact]
    public void Create_NormalizesDatesToUtc()
    {
        var publishedAt = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Local);
        var deadline = new DateTime(2026, 6, 30, 0, 0, 0, DateTimeKind.Local);

        var bando = Bando.Create(
            title: "Audizione orchestra",
            issuerName: "Teatro",
            issuerType: "Fondazione",
            sourceName: "Fonte",
            sourceUrl: "https://example.com/bando",
            bodyText: "Audizione orchestra",
            isPublic: true,
            confidenceScore: 0.9m,
            status: "Pubblicato",
            publishedAt: publishedAt,
            deadline: deadline);

        Assert.Equal(DateTimeKind.Utc, bando.PublishedAt!.Value.Kind);
        Assert.Equal(DateTimeKind.Utc, bando.Deadline!.Value.Kind);
    }
}