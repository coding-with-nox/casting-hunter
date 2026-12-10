using CastingRadar.Application.Connectors.Runtime;
using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Application.UseCases.ScrapeBandiPhaseOne;

/// <summary>
/// Facciata dei tre endpoint /api/bandi/scrape-p*: seleziona le fonti bandi legacy abilitate per priorita' e categoria
/// ed esegue ciascuna tramite <see cref="DataSourceRunner"/> (stessa pipeline dello scheduler: scoring configurabile,
/// dedup, esclusioni utente, storico). Il risultato mantiene il formato storico.
/// </summary>
public class ScrapeBandiPhaseOneHandler(
    IBandoSourceRepository sourceRepository,
    DataSourceRunner runner,
    ILogger<ScrapeBandiPhaseOneHandler> logger)
{
    public Task<BandoScrapeResult> HandleAsync(CancellationToken ct = default) =>
        HandleAsync(1, 4, "P1", ct);

    public async Task<BandoScrapeResult> HandleAsync(int minPriority, int maxPriority, string? categoryPrefix = null, CancellationToken ct = default)
    {
        var enabledSources = (await sourceRepository.GetAllAsync(ct))
            .Where(source => source.IsEnabled && source.Priority >= minPriority && source.Priority <= maxPriority)
            .Where(source => categoryPrefix is null || (source.Category ?? string.Empty).StartsWith(categoryPrefix, StringComparison.OrdinalIgnoreCase))
            .OrderBy(source => source.Priority)
            .ToList();

        var touchedSources = new List<string>();
        var totalFound = 0;
        var totalEligible = 0;
        var totalNew = 0;

        foreach (var source in enabledSources)
        {
            logger.LogInformation("Scraping bandi source {SourceName}", source.Name);
            var result = await runner.RunAsync(source.Id, RunTrigger.Manual, ct);
            if (result.Status == RunStatus.Skipped) continue;

            touchedSources.Add(source.Name);
            totalFound += result.Found;
            totalEligible += result.Eligible;
            totalNew += result.New;
        }

        return new BandoScrapeResult(totalFound, totalEligible, totalNew, touchedSources);
    }
}

public record BandoScrapeResult(
    int TotalFound,
    int TotalEligible,
    int TotalNew,
    IReadOnlyList<string> Sources);
