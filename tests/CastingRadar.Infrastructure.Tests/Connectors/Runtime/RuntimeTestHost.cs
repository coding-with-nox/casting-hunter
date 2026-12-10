using System.Runtime.CompilerServices;
using CastingRadar.Application.Connectors;
using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure;
using CastingRadar.Infrastructure.Persistence;
using CastingRadar.Infrastructure.Tests.Connectors.TestKit;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CastingRadar.Infrastructure.Tests.Connectors.Runtime;

/// <summary>Connettore finto: il comportamento di ogni run e' uno script. Registra contesto e invocazioni.</summary>
public sealed class ScriptedConnector(string type = ScriptedConnector.DefaultType) : IDataSourceConnector
{
    public const string DefaultType = "test-scripted";

    public string ConnectorType => type;
    public DataSourceKind Kind => DataSourceKind.Bando;
    public ConnectorOutputs Outputs => ConnectorOutputs.Bando | ConnectorOutputs.Lead | ConnectorOutputs.PageChange;
    public IReadOnlyList<DataSourceSeed> Seeds => [];

    /// <summary>Script del run: items da emettere; per fallire lanciare dallo script.</summary>
    public Func<ConnectorContext, CancellationToken, IAsyncEnumerable<ConnectorItem>> Script { get; set; } =
        (_, _) => Items();

    public Action<string?>? OnValidate { get; set; }

    public List<ConnectorContext> Contexts { get; } = [];
    public int Calls => Contexts.Count;
    public List<string> Order { get; } = [];

    public void ValidateOptions(string? optionsJson) => OnValidate?.Invoke(optionsJson);

    public IAsyncEnumerable<ConnectorItem> FetchAsync(ConnectorContext ctx, CancellationToken ct)
    {
        lock (Contexts) { Contexts.Add(ctx); Order.Add(ctx.Source.Name); }
        return Script(ctx, ct);
    }

    public static async IAsyncEnumerable<ConnectorItem> Items(params ConnectorItem[] items)
    {
        foreach (var i in items) { yield return i; await Task.Yield(); }
    }

    /// <summary>Emette gli item e poi lancia.</summary>
    public static async IAsyncEnumerable<ConnectorItem> ItemsThenThrow(Exception error, params ConnectorItem[] items)
    {
        foreach (var i in items) { yield return i; await Task.Yield(); }
        throw error;
    }

    public static async IAsyncEnumerable<ConnectorItem> Throw(Exception error)
    {
        await Task.Yield();
        throw error;
#pragma warning disable CS0162
        yield break;
#pragma warning restore CS0162
    }
}

/// <summary>
/// Host DI reale (Infrastructure + SQLite su file temporaneo + migrazioni), con connettore, fetcher, lead sink,
/// notifiche e orologio sostituiti. Nessuna rete. Le fonti seed sono rimosse: restano solo quelle create dal test.
/// </summary>
public sealed class RuntimeTestHost : IAsyncDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"runtime-tests-{Guid.NewGuid():N}.db");

    public ServiceProvider Services { get; private set; } = null!;
    public ScriptedConnector Connector { get; } = new();
    public FixedTimeProvider Clock { get; } = new();
    public InMemoryLeadSink Leads { get; } = new();
    public FixturePoliteFetcher Fetcher { get; } = new();

    public static async Task<RuntimeTestHost> CreateAsync(Action<IServiceCollection>? configure = null)
    {
        var host = new RuntimeTestHost();
        await host.InitAsync(configure);
        return host;
    }

    private async Task InitAsync(Action<IServiceCollection>? configure)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}",
        }).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(config, usePostgres: false);

        services.AddSingleton<IDataSourceConnector>(Connector);
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<ILeadSink>(Leads);
        services.AddSingleton<IPoliteFetcherFactory>(new FixedFetcherFactory(Fetcher));
        services.AddScoped<INotificationService, NoopNotificationService>();
        configure?.Invoke(services);

        Services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = false });
        await Services.MigrateAsync();

        await using var db = NewDb();
        await db.DataSources.ExecuteDeleteAsync();
    }

    public CastingRadarDbContext NewDb() => Services.CreateScope().ServiceProvider.GetRequiredService<CastingRadarDbContext>();

    /// <summary>Crea una fonte del connettore finto e restituisce l'id.</summary>
    public async Task<int> AddSourceAsync(
        string name = "Fonte A", ScheduleMode mode = ScheduleMode.Interval, int? interval = 60, string? cron = null,
        int priority = 100, bool enabled = true, string? connectorType = null, string? optionsJson = null,
        Action<DataSource>? customize = null)
    {
        using var scope = Services.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IDataSourceRepository>();
        var s = DataSource.Create(name, DataSourceKind.Bando, connectorType ?? Connector.ConnectorType,
            "https://example.org/", priority: priority, isEnabled: enabled, scheduleMode: mode == ScheduleMode.Cron ? ScheduleMode.Manual : mode,
            intervalMinutes: mode == ScheduleMode.Interval ? interval : null, now: Clock.GetUtcNow().UtcDateTime);
        if (mode == ScheduleMode.Cron) s.SetSchedule(ScheduleMode.Cron, null, cron);
        if (optionsJson is not null) s.SetOptionsJson(optionsJson);
        customize?.Invoke(s);
        await repo.AddAsync(s);
        return s.Id;
    }

    public async Task<T> WithRepoAsync<T>(Func<IDataSourceRepository, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<IDataSourceRepository>());
    }

    public Task<DataSource> GetSourceAsync(int id) =>
        WithRepoAsync(async r => (await r.GetByIdAsync(id))!);

    public async Task<IReadOnlyList<DataSourceRun>> GetRunsAsync(int id)
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IDataSourceRunRepository>().ListAsync(id, 50);
    }

    public async Task<int> CountBandiAsync()
    {
        await using var db = NewDb();
        return await db.Bandi.CountAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (Services is not null) await Services.DisposeAsync();
        SqliteConnection.ClearAllPools();
        try { File.Delete(_dbPath); } catch { /* best effort */ }
    }

    public static BandoCandidate Bando(string n, string? externalId = null) => new(
        $"Bando teatro numero {n}", $"https://example.org/bandi/{n}",
        $"Avviso pubblico per attori e compagnie teatrali, numero {n}.", externalId);

    public static LeadCandidate Lead(string name, string? cf = "01234567890", string? comune = "Firenze", string? signal = null) => new(
        name, cf, comune, "FI", "Toscana", "https://example.org/gare", Signals:
        signal is null ? null : [new LeadSignal("GaraSpettacolo", signal, "CIG123", null)]);

    private sealed class FixedFetcherFactory(IPoliteFetcher fetcher) : IPoliteFetcherFactory
    {
        public IPoliteFetcher Create(DataSource source) => fetcher;
    }

    private sealed class NoopNotificationService : INotificationService
    {
        public Task SendAsync(CastingCall call, CancellationToken ct = default) => Task.CompletedTask;
        public Task SendPageChangeAsync(string callName, string url, CancellationToken ct = default) => Task.CompletedTask;
    }
}
