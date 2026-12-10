using CastingRadar.Application.Connectors;
using CastingRadar.Application.Interfaces;
using CastingRadar.Application.UseCases.ScrapeAllSources;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using CastingRadar.Domain.ValueObjects;
using CastingRadar.Infrastructure;
using CastingRadar.Infrastructure.Connectors.Legacy;
using CastingRadar.Infrastructure.Tests.Connectors.TestKit;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace CastingRadar.Infrastructure.Tests.Connectors.Legacy.Casting;

/// <summary>
/// Equivalenti dei vecchi test di ScrapeAllSourcesHandler, ora sulla pipeline reale (handler facciata ->
/// DataSourceRunner -> LegacyCastingConnector -> CastingIngestor) con DB SQLite su file temporaneo.
/// </summary>
public sealed class LegacyCastingPipelineTests : IAsyncLifetime
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"legacy-casting-{Guid.NewGuid():N}.db");
    private readonly Mock<INotificationService> _notifications = new();
    private readonly Mock<ICastingScraperStrategy> _scraper = new();
    private readonly FixturePoliteFetcher _fetcher = new();
    private ServiceProvider _provider = null!;

    public async Task InitializeAsync()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}",
        }).Build();

        _scraper.Setup(s => s.IsEnabled).Returns(true);
        _scraper.Setup(s => s.SourceName).Returns("TestSource");
        _scraper.Setup(s => s.Region).Returns(SourceRegion.Italy);

        var fetchers = new Mock<IPoliteFetcherFactory>();
        fetchers.Setup(f => f.Create(It.IsAny<DataSource>())).Returns(_fetcher);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(config);
        services.AddInfrastructure(config, usePostgres: false);
        services.RemoveAll<ICastingScraperStrategy>();
        services.AddScoped(_ => _scraper.Object);
        services.RemoveAll<INotificationService>();
        services.AddSingleton(_notifications.Object);
        services.RemoveAll<IPoliteFetcherFactory>();
        services.AddSingleton(fetchers.Object);
        _provider = services.BuildServiceProvider();

        await _provider.MigrateAsync();
        await using var scope = _provider.CreateAsyncScope();
        var repo = scope.ServiceProvider.GetRequiredService<IDataSourceRepository>();
        foreach (var legacy in await repo.ListAsync(DataSourceKind.Casting))
            await repo.DeleteAsync(legacy.Id);
    }

    public async Task DisposeAsync()
    {
        await _provider.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(_dbPath) + "*"))
            try { File.Delete(f); } catch (IOException) { }
    }

    private static CastingCall MakeCall(string title = "Test", string url = "https://example.com/1") =>
        CastingCall.Create(title, "Description", url, "TestSource", CastingType.Film, SourceRegion.Italy);

    private async Task AddSourceAsync(string name = "TestSource", string? url = null, bool enabled = true)
    {
        await using var scope = _provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IDataSourceRepository>()
            .AddAsync(DataSource.CreateCasting(name, SourceRegion.Italy, url, enabled));
    }

    private async Task<ScrapeResult> ScrapeAllAsync()
    {
        await using var scope = _provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ScrapeAllSourcesHandler>().HandleAsync();
    }

    private async Task<int> CountAsync()
    {
        await using var scope = _provider.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ICastingRepository>().GetAllAsync(
            ScraperFilter.Default with { Regions = null, GenderFilter = null, ShowHidden = true })).Count();
    }

    [Fact]
    public async Task NewCall_SavedAndNotified()
    {
        await AddSourceAsync();
        var call = MakeCall();
        _scraper.Setup(s => s.ScrapeAsync(It.IsAny<ScraperFilter>(), It.IsAny<CancellationToken>())).ReturnsAsync([call]);

        var result = await ScrapeAllAsync();

        Assert.Equal(1, result.TotalFound);
        Assert.Equal(1, result.TotalNew);
        Assert.Equal(1, await CountAsync());
        _notifications.Verify(n => n.SendAsync(It.Is<CastingCall>(c => c.ContentHash == call.ContentHash),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DuplicateCall_NotSavedNorNotified()
    {
        await AddSourceAsync();
        _scraper.Setup(s => s.ScrapeAsync(It.IsAny<ScraperFilter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => [MakeCall()]);

        await ScrapeAllAsync();
        _notifications.Invocations.Clear();
        var second = await ScrapeAllAsync();

        Assert.Equal(1, second.TotalFound);
        Assert.Equal(0, second.TotalNew);
        Assert.Equal(1, await CountAsync());
        _notifications.Verify(n => n.SendAsync(It.IsAny<CastingCall>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DuplicatesInsideSameRun_SavedOnce()
    {
        await AddSourceAsync();
        _scraper.Setup(s => s.ScrapeAsync(It.IsAny<ScraperFilter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([MakeCall(), MakeCall()]);

        var result = await ScrapeAllAsync();

        Assert.Equal(2, result.TotalFound);
        Assert.Equal(1, result.TotalNew);
    }

    [Fact]
    public async Task DisabledStrategy_SkippedWithoutScraping()
    {
        _scraper.Setup(s => s.IsEnabled).Returns(false);
        await AddSourceAsync();

        var result = await ScrapeAllAsync();

        Assert.Equal(0, result.TotalFound);
        _scraper.Verify(s => s.ScrapeAsync(It.IsAny<ScraperFilter>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DisabledDbSource_Skipped()
    {
        await AddSourceAsync(enabled: false);

        var result = await ScrapeAllAsync();

        Assert.Equal(0, result.TotalFound);
        _scraper.Verify(s => s.ScrapeAsync(It.IsAny<ScraperFilter>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Notifications_CappedAt10PerSourceRun()
    {
        await AddSourceAsync();
        var calls = Enumerable.Range(1, 15).Select(i => MakeCall($"Call {i}", $"https://example.com/{i}")).ToList();
        _scraper.Setup(s => s.ScrapeAsync(It.IsAny<ScraperFilter>(), It.IsAny<CancellationToken>())).ReturnsAsync(calls);

        var result = await ScrapeAllAsync();

        Assert.Equal(15, result.TotalNew);
        _notifications.Verify(n => n.SendAsync(It.IsAny<CastingCall>(), It.IsAny<CancellationToken>()), Times.Exactly(10));
    }

    [Fact]
    public async Task ScraperFailure_RecordedOnSource_OthersContinue()
    {
        await AddSourceAsync();
        _scraper.Setup(s => s.ScrapeAsync(It.IsAny<ScraperFilter>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));

        var result = await ScrapeAllAsync();

        Assert.Equal(0, result.TotalFound);
        await using var scope = _provider.CreateAsyncScope();
        var source = (await scope.ServiceProvider.GetRequiredService<IDataSourceRepository>()
            .GetByNameAsync(DataSourceKind.Casting, "TestSource"))!;
        Assert.Equal(RunStatus.Error, source.LastRunStatus);
    }

    [Fact]
    public async Task NamedScrape_UnknownSource_ReturnsNull()
    {
        await using var scope = _provider.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ScrapeAllSourcesHandler>();
        Assert.Null(await handler.HandleAsync("Missing"));
    }

    [Fact]
    public async Task GenericSource_WithoutStrategy_ExtractsLinksViaPoliteFetcher()
    {
        await AddSourceAsync("Generic", "https://generic.example/casting");
        _fetcher.Map("https://generic.example/casting", FixtureResponse.Text(
            "<a href=\"/c/1\"><h2>Provino film &amp; serie</h2></a><a href=\"https://other.example/2\"><strong>Altro annuncio</strong></a>"));

        await using var scope = _provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ScrapeAllSourcesHandler>().HandleAsync("Generic");

        Assert.Equal(2, result!.TotalFound);
        Assert.Equal(2, result.TotalNew);
        _scraper.Verify(s => s.ScrapeAsync(It.IsAny<ScraperFilter>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void GenericLinks_SameContentHashAsLegacyHandler_AndCappedAt20()
    {
        var source = DataSourceInfo.FromEntity(DataSource.CreateCasting("Generic", SourceRegion.Italy, "https://generic.example/casting"));
        var html = string.Concat(Enumerable.Range(1, 25).Select(i => $"<a href=\"/c/{i}\"><h2>Titolo numero {i}</h2></a>"))
                   + "<a href=\"/x\"><h2>   </h2></a>";

        var calls = GenericLinksCastingScraper.Extract(source, html);

        Assert.Equal(20, calls.Count);
        var expected = CastingCall.Create("Titolo numero 1", string.Empty, "https://generic.example/c/1", "Generic",
            CastingType.Altro, SourceRegion.Italy);
        Assert.Equal(expected.ContentHash, calls[0].ContentHash);
        Assert.Equal(CastingType.Altro, calls[0].Type);
    }

    [Fact]
    public async Task Connector_SourceWithoutStrategyAndUrl_IsConfigError()
    {
        var connector = new LegacyCastingConnector([], new ConfigurationBuilder().Build());
        var ctx = ConnectorTestContext.Create(_fetcher, DataSource.CreateCasting("Orfana", SourceRegion.Italy));

        var ex = await Assert.ThrowsAsync<ConnectorException>(
            () => ConnectorTestContext.ToListAsync(connector.FetchAsync(ctx, CancellationToken.None)));
        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
    }
}
