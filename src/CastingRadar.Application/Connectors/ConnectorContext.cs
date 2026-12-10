using CastingRadar.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Application.Connectors;

/// <summary>Tutto cio' che un connettore riceve per un run. Nessun DbContext, repository o HttpClient.</summary>
public sealed record ConnectorContext(
    DataSourceInfo Source,
    IPoliteFetcher Http,
    TimeProvider Clock,
    /// <summary>LastSuccessAt della fonte, per run incrementali (null al primo run).</summary>
    DateTime? SinceUtc,
    /// <summary>Checkpoint del run precedente (DataSource.StateJson).</summary>
    string? StateJson,
    RunTrigger Trigger,
    ILogger Logger)
{
    public T GetOptions<T>() where T : new() => ConnectorOptionsJson.Parse<T>(Source.OptionsJson);
}
