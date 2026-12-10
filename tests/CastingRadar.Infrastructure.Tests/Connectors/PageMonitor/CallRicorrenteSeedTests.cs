using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.PageMonitor;
using CastingRadar.Infrastructure.Persistence;
using CastingRadar.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CastingRadar.Infrastructure.Tests.Connectors.PageMonitor;

public class CallRicorrenteSeedDataTests
{
    [Fact]
    public void Has22Calls_WithUniqueNames()
    {
        Assert.Equal(22, CallRicorrenteSeedData.Calls.Count);
        Assert.Equal(22, CallRicorrenteSeedData.Calls.Select(c => c.Name).Distinct().Count());
    }

    [Fact]
    public void EveryCallWithUrl_HasAMonitorSource_AndOthersHaveNone()
    {
        var names = CallRicorrenteSeedData.MonitorSeeds.Select(s => s.Name).ToHashSet();
        foreach (var c in CallRicorrenteSeedData.Calls)
        {
            var monitor = CallRicorrenteSeedData.MonitorNameFor(c);
            if (c.Url is null) Assert.Null(monitor);
            else Assert.Contains(monitor!, names);
        }
        // Le call senza URL nella ricerca: nessuna URL inventata.
        Assert.Equal(4, CallRicorrenteSeedData.Calls.Count(c => c.Url is null));
    }

    [Fact]
    public void MonitorSeeds_AreWeeklyHonestRespectingAndUniqueAndValid()
    {
        var seeds = CallRicorrenteSeedData.MonitorSeeds;
        Assert.Equal(seeds.Count, seeds.Select(s => s.Name).Distinct().Count());
        var connector = new PageMonitorConnector();
        foreach (var s in seeds)
        {
            Assert.Equal(DataSourceKind.PageMonitor, s.Kind);
            Assert.Equal(ScheduleMode.Interval, s.ScheduleMode);
            Assert.Equal(10080, s.IntervalMinutes);
            Assert.Equal(RobotsPolicy.Respect, s.RobotsPolicy);
            Assert.Equal(UserAgentPolicy.Honest, s.UserAgentPolicy);
            Assert.True(Uri.TryCreate(s.BaseUrl, UriKind.Absolute, out var u) && u.Scheme is "http" or "https");
            Assert.Contains("Verifica 2026-12-09", s.Notes);
            connector.ValidateOptions(s.OptionsJson);
            _ = s.ToEntity(PageMonitorConnector.Type); // vincoli di dominio
        }
    }

    [Fact]
    public void RequiredPortals_AreMonitored()
    {
        var urls = CallRicorrenteSeedData.MonitorSeeds.Select(s => s.BaseUrl).ToList();
        Assert.Contains("https://www.regione.toscana.it/bandi-aperti", urls);
        Assert.Contains("https://spettacolo.cultura.gov.it/", urls);
        Assert.Contains("https://www.perchicrea.it/bandi/", urls);
        Assert.Contains("https://www.ilsonar.it/infobandi.php", urls);
    }

    [Fact]
    public void DownSource_IsDisabledAndNoted_HomePagesAreFlagged()
    {
        var prato = CallRicorrenteSeedData.MonitorSeeds.Single(s => s.Name.EndsWith("Prato Estate"));
        Assert.False(prato.IsEnabled);
        Assert.Contains("NON risponde", prato.Notes);
        var cr = CallRicorrenteSeedData.MonitorSeeds.Single(s => s.Name.Contains("Fondazione CR"));
        Assert.Contains("home page", cr.Notes);
    }

    [Theory]
    [InlineData("feb→mar", 2, 3, Ricorrenza.Annuale, false)]
    [InlineData("feb→apr", 2, 4, Ricorrenza.Annuale, false)]
    [InlineData("mar (stima)", 3, 3, Ricorrenza.Annuale, true)]
    [InlineData("mar-apr (stima)", 3, 4, Ricorrenza.Annuale, true)]
    [InlineData("mag-giu", 5, 6, Ricorrenza.Annuale, false)]
    [InlineData("lug (anni alterni)", 7, 7, Ricorrenza.AnniAlterni, false)]
    [InlineData("ott→apr", 10, 4, Ricorrenza.Annuale, false)]
    [InlineData("ott-nov (stima)", 10, 11, Ricorrenza.Annuale, true)]
    [InlineData("nov→dic", 11, 12, Ricorrenza.Annuale, false)]
    [InlineData("primavera", null, null, Ricorrenza.Annuale, false)]
    [InlineData("estate→ott", null, null, Ricorrenza.Annuale, false)]
    [InlineData("triennale", null, null, Ricorrenza.Triennale, false)]
    [InlineData("n.d.", null, null, Ricorrenza.NonDefinita, false)]
    public void ApertureParser_MapsOnlyUnambiguousMonths(string text, int? from, int? to, Ricorrenza rec, bool estimate)
    {
        var a = ApertureParser.Parse(text);
        Assert.Equal((from, to, rec, estimate), (a.FromMonth, a.ToMonth, a.Recurrence, a.IsEstimate));
    }

    [Theory]
    [InlineData("entrambe", ProgettoTarget.Entrambi)]
    [InlineData("Penelope", ProgettoTarget.Penelope)]
    [InlineData("Le mani (under 30)", ProgettoTarget.LeMani)]
    [InlineData("Le mani", ProgettoTarget.LeMani)]
    [InlineData("nuovo progetto under 35", ProgettoTarget.NonSpecificato)]
    [InlineData("under 35", ProgettoTarget.NonSpecificato)]
    [InlineData("indiretto", ProgettoTarget.NonSpecificato)]
    [InlineData("nuova produzione", ProgettoTarget.NonSpecificato)]
    public void ApertureParser_MapsAdattaA(string text, ProgettoTarget expected) =>
        Assert.Equal(expected, ApertureParser.ParseTarget(text));

    [Fact]
    public void ToEntity_KeepsOriginalTexts_AndDefaultsToDaVerificare()
    {
        var seed = CallRicorrenteSeedData.Calls.Single(c => c.Name.StartsWith("Direction Under 30"));
        var e = CallRicorrenteSeedData.ToEntity(seed);
        Assert.Equal("mar-apr (stima)", e.ApertureText);
        Assert.True(e.IsEstimate);
        Assert.Equal(ProgettoTarget.LeMani, e.TargetProject);
        Assert.Equal("Le mani (under 30)", e.TargetNote);
        Assert.Equal(Reliability.DaVerificare, e.Reliability);
        Assert.Null(e.VerifiedAt);
        Assert.Equal(CallRicorrenteSeedData.Origin, e.Origin);
    }
}

public sealed class SeededDb : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    public SeededDb()
    {
        _conn.Open();
        using var db = NewDb();
        db.Database.EnsureCreated();
    }
    public CastingRadarDbContext NewDb() =>
        new(new DbContextOptionsBuilder<CastingRadarDbContext>().UseSqlite(_conn).Options);
    public void Dispose() => _conn.Dispose();
}

public class CallRicorrenteSeederTests
{
    private static async Task<int> Seed(SeededDb s)
    {
        await using var db = s.NewDb();
        return await CallRicorrenteSeeder.SeedAsync(
            new DataSourceRepository(db), new CastingRadar.Infrastructure.Persistence.Repositories.CallRicorrenteRepository(db), DateTime.UtcNow);
    }

    [Fact]
    public async Task Seed_CreatesCallsAndLinkedSources_AndIsIdempotent()
    {
        using var s = new SeededDb();
        Assert.Equal(22, await Seed(s));
        Assert.Equal(0, await Seed(s));

        await using var db = s.NewDb();
        Assert.Equal(22, await db.CallRicorrenti.CountAsync());
        var sources = await db.DataSources.Where(x => x.Kind == DataSourceKind.PageMonitor).ToListAsync();
        Assert.Equal(CallRicorrenteSeedData.MonitorSeeds.Count, sources.Count);
        Assert.All(sources, x => Assert.Equal("page-monitor", x.ConnectorType));

        var calls = await db.CallRicorrenti.ToListAsync();
        Assert.All(calls.Where(c => c.Url is null), c => Assert.Null(c.DataSourceId));
        Assert.All(calls.Where(c => c.Url is not null), c => Assert.NotNull(c.DataSourceId));
        // le 3 call "n.d." condividono la stessa fonte ilsonar.it
        Assert.Single(calls.Where(c => c.ApertureText == "n.d.").Select(c => c.DataSourceId).Distinct());
    }

    [Fact]
    public async Task Seed_NeverOverwritesUserEdits()
    {
        using var s = new SeededDb();
        await Seed(s);
        await using (var db = s.NewDb())
        {
            var call = await db.CallRicorrenti.FirstAsync(c => c.Name == "Torino Fringe");
            call.Update("ago→set", "controllato a mano", Reliability.Verificato, DateTime.UtcNow);
            var src = await db.DataSources.FirstAsync(x => x.Name == "Monitor - Torino Fringe");
            src.SetEnabled(false);
            await db.SaveChangesAsync();
        }

        await Seed(s);

        await using var check = s.NewDb();
        var after = await check.CallRicorrenti.FirstAsync(c => c.Name == "Torino Fringe");
        Assert.Equal("ago→set", after.ApertureText);
        Assert.Equal("controllato a mano", after.Notes);
        Assert.Equal(Reliability.Verificato, after.Reliability);
        Assert.False((await check.DataSources.FirstAsync(x => x.Name == "Monitor - Torino Fringe")).IsEnabled);
    }

    [Fact]
    public async Task Repository_ReportsUnreviewedChanges()
    {
        using var s = new SeededDb();
        await Seed(s);
        await using var db = s.NewDb();
        var src = await db.DataSources.FirstAsync(x => x.Name == "Monitor - Torino Fringe");
        db.PageChangeEvents.Add(PageChangeEvent.Create(src.Id, "https://www.tofringe.it/", "a", "b", DateTime.UtcNow));
        await db.SaveChangesAsync();

        var ids = await new CastingRadar.Infrastructure.Persistence.Repositories.CallRicorrenteRepository(db).GetDataSourceIdsWithUnreviewedChangesAsync();

        Assert.Equal([src.Id], ids);
    }
}
