using CastingRadar.Application.Connectors;
using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Infrastructure.Connectors.PageMonitor;

/// <summary>
/// Seed del registro: per ogni call inserisce la riga se manca il nome (mai sovrascrive modifiche utente) e,
/// se ha un URL, la DataSource PageMonitor collegata (inserita se manca (Kind, Name)). Idempotente e sicuro con
/// API e Worker concorrenti. Non fallisce se un URL e' giu': l'esito e' nelle Notes della fonte.
/// </summary>
public static class CallRicorrenteSeeder
{
    public static async Task<int> SeedAsync(
        IDataSourceRepository sources, ICallRicorrenteRepository calls, DateTime now, CancellationToken ct = default)
    {
        var seedsByName = CallRicorrenteSeedData.MonitorSeeds.ToDictionary(s => s.Name);
        var created = 0;

        foreach (var seed in CallRicorrenteSeedData.MonitorSeeds)
            await sources.TryAddAsync(seed.ToEntity(PageMonitorConnector.Type, now), ct);

        foreach (var c in CallRicorrenteSeedData.Calls)
        {
            if (await calls.GetByNameAsync(c.Name, ct) is not null) continue;
            var entity = CallRicorrenteSeedData.ToEntity(c);
            if (CallRicorrenteSeedData.MonitorNameFor(c) is { } monitorName && seedsByName.ContainsKey(monitorName))
                entity.LinkDataSource((await sources.GetByNameAsync(DataSourceKind.PageMonitor, monitorName, ct))?.Id);
            if (await calls.TryAddAsync(entity, ct)) created++;
        }
        return created;
    }
}

/// <summary>Esegue il seed all'avvio (dopo MigrateAsync, che precede app.Run). Errori loggati, mai fatali.</summary>
public sealed class CallRicorrenteSeedHostedService(
    IServiceScopeFactory scopeFactory, TimeProvider clock, ILogger<CallRicorrenteSeedHostedService> logger)
    : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var created = await CallRicorrenteSeeder.SeedAsync(
                scope.ServiceProvider.GetRequiredService<IDataSourceRepository>(),
                scope.ServiceProvider.GetRequiredService<ICallRicorrenteRepository>(),
                clock.GetUtcNow().UtcDateTime, ct);
            if (created > 0) logger.LogInformation("Registro call ricorrenti: {Count} call inserite", created);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Seed del registro call ricorrenti non riuscito");
        }
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}

/// <summary>Registrazione (scansione di AddConnectors): repository e seed all'avvio.</summary>
public sealed class PageMonitorModule : IConnectorModule
{
    public void Register(IServiceCollection services)
    {
        services.AddScoped<ICallRicorrenteRepository, CallRicorrenteRepository>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddHostedService<CallRicorrenteSeedHostedService>();
    }
}
