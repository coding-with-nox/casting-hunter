using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Application.Connectors.Runtime;

/// <summary>
/// Dopo MigrateAsync (API e Worker): inserisce le righe dichiarate dai connettori (Seeds) e quelle degli scraper
/// casting legacy registrati se mancano (Kind, Name). Non sovrascrive mai righe esistenti, salvo marcare
/// IsBuiltIn i casting legacy registrati. Idempotente e sicuro con processi concorrenti.
/// </summary>
public sealed class DataSourceSeeder(
    IDataSourceRepository sources,
    ConnectorRegistry registry,
    IEnumerable<ICastingScraperStrategy> castingScrapers,
    ILogger<DataSourceSeeder> logger)
{
    public async Task<int> SeedAsync(CancellationToken ct = default)
    {
        var created = 0;

        foreach (var connector in registry.All)
        {
            foreach (var seed in connector.Seeds)
            {
                if (await sources.ExistsAsync(seed.Kind, seed.Name, ct)) continue;
                if (await sources.TryAddAsync(seed.ToEntity(connector.ConnectorType), ct)) created++;
            }
        }

        foreach (var scraper in castingScrapers)
        {
            var existing = await sources.GetByNameAsync(DataSourceKind.Casting, scraper.SourceName, ct);
            if (existing is null)
            {
                var row = DataSource.CreateCasting(scraper.SourceName, scraper.Region, isEnabled: true, isBuiltIn: true);
                if (await sources.TryAddAsync(row, ct)) created++;
            }
            else if (!existing.IsBuiltIn && existing.ConnectorType == LegacyConnectorTypes.Casting)
            {
                existing.SetBuiltIn(true);
                await sources.UpdateAsync(existing, ct);
            }
        }

        if (created > 0) logger.LogInformation("DataSourceSeeder: {Count} fonti create", created);
        return created;
    }
}
