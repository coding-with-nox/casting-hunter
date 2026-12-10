using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Connectors;

/// <summary>Snapshot immutabile di una DataSource per il connettore (nessun riferimento all'entita' tracciata).</summary>
public sealed record DataSourceInfo(
    int Id, string Name, DataSourceKind Kind, string ConnectorType, string? BaseUrl,
    SourceRegion Region, string? Regione, string? Category, int Priority, bool IsOfficial,
    string? OptionsJson, string? LicenseName, string? LicenseUrl,
    RobotsPolicy RobotsPolicy, UserAgentPolicy UserAgentPolicy, int? MinDelayMs)
{
    public static DataSourceInfo FromEntity(DataSource s) => new(
        s.Id, s.Name, s.Kind, s.ConnectorType, s.BaseUrl, s.Region, s.Regione, s.Category, s.Priority,
        s.IsOfficial, s.OptionsJson, s.LicenseName, s.LicenseUrl, s.RobotsPolicy, s.UserAgentPolicy, s.MinDelayMs);
}
