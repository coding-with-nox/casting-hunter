using CastingRadar.Application.Connectors.Runtime;
using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Application.UseCases.ScrapeAllSources;

/// <summary>
/// Facciata del <see cref="DataSourceRunner"/> per i casting (connettore legacy-casting): esegue a mano, in
/// sequenza, le fonti Casting abilitate. Dedup, notifiche (tetto 10 per fonte) e stato fonte sono della pipeline.
/// </summary>
public class ScrapeAllSourcesHandler(
    IDataSourceRepository sources,
    DataSourceRunner runner,
    ILogger<ScrapeAllSourcesHandler> logger)
{
    public async Task<ScrapeResult> HandleAsync(CancellationToken ct = default)
    {
        int totalFound = 0, totalNew = 0;
        foreach (var source in await sources.ListAsync(DataSourceKind.Casting, enabled: true, ct))
        {
            var r = await RunAsync(source, ct);
            totalFound += r.TotalFound;
            totalNew += r.TotalNew;
        }

        logger.LogInformation("Scrape complete. Found={Found}, New={New}", totalFound, totalNew);
        return new ScrapeResult(totalFound, totalNew);
    }

    /// <summary>Esegue una sola fonte casting per nome; null se non esiste. Una fonte disattivata e' saltata (0/0).</summary>
    public async Task<ScrapeResult?> HandleAsync(string sourceName, CancellationToken ct = default)
    {
        var source = await sources.GetByNameAsync(DataSourceKind.Casting, sourceName, ct);
        if (source is null) return null;
        return source.IsEnabled ? await RunAsync(source, ct) : new ScrapeResult(0, 0);
    }

    private async Task<ScrapeResult> RunAsync(DataSource source, CancellationToken ct)
    {
        var result = await runner.RunAsync(source.Id, RunTrigger.Manual, ct);
        logger.LogInformation("{Source}: status={Status}, found={Found}, new={New}",
            source.Name, result.Status, result.Found, result.New);
        return new ScrapeResult(result.Found, result.New);
    }
}

public record ScrapeResult(int TotalFound, int TotalNew);
