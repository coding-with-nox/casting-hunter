using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;

namespace CastingRadar.Infrastructure.Tests.Connectors.TestKit;

/// <summary>Costruisce un ConnectorContext di test (fetcher finto, orologio fisso, logger nullo).</summary>
public static class ConnectorTestContext
{
    public static ConnectorContext Create(
        IPoliteFetcher http,
        DataSourceSeed seed,
        string connectorType,
        TimeProvider? clock = null,
        DateTime? sinceUtc = null,
        string? stateJson = null,
        RunTrigger trigger = RunTrigger.Manual,
        string? optionsJson = null)
    {
        var entity = seed.ToEntity(connectorType, (clock ?? new FixedTimeProvider()).GetUtcNow().UtcDateTime);
        if (optionsJson is not null) entity.SetOptionsJson(optionsJson);
        return Create(http, entity, clock, sinceUtc, stateJson, trigger);
    }

    public static ConnectorContext Create(
        IPoliteFetcher http,
        DataSource source,
        TimeProvider? clock = null,
        DateTime? sinceUtc = null,
        string? stateJson = null,
        RunTrigger trigger = RunTrigger.Manual) =>
        new(DataSourceInfo.FromEntity(source), http, clock ?? new FixedTimeProvider(), sinceUtc, stateJson, trigger,
            NullLogger.Instance);

    /// <summary>Consuma un flusso di item in lista.</summary>
    public static async Task<List<T>> ToListAsync<T>(IAsyncEnumerable<T> source, CancellationToken ct = default)
    {
        var list = new List<T>();
        await foreach (var item in source.WithCancellation(ct)) list.Add(item);
        return list;
    }
}
