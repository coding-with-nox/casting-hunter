using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Connectors;

/// <summary>
/// Riga di DataSource dichiarata da un connettore. Mai dati inventati: licenza, URL e note solo se noti
/// (altrimenti null / "da verificare"). UserAgentPolicy=Browser richiede UserAgentExceptionReason,
/// RobotsPolicy=Ignore richiede RobotsExceptionReason.
/// </summary>
public sealed record DataSourceSeed(
    string Name,
    DataSourceKind Kind,
    string? BaseUrl = null,
    ScheduleMode ScheduleMode = ScheduleMode.Interval,
    int? IntervalMinutes = null,
    string? OptionsJson = null,
    string? LicenseName = null,
    string? LicenseUrl = null,
    string? LicenseNotes = null,
    RobotsPolicy RobotsPolicy = RobotsPolicy.Respect,
    string? RobotsExceptionReason = null,
    UserAgentPolicy UserAgentPolicy = UserAgentPolicy.Honest,
    string? UserAgentExceptionReason = null,
    SourceRegion Region = SourceRegion.Italy,
    string? Regione = null,
    string? Category = null,
    int Priority = 100,
    bool IsOfficial = true,
    bool IsEnabled = true,
    int? MinDelayMs = null,
    /// <summary>Es. esito della verifica del robots.txt dell'host con data.</summary>
    string? Notes = null)
{
    public DataSource ToEntity(string connectorType, DateTime? now = null)
    {
        var s = DataSource.Create(Name, Kind, connectorType, BaseUrl, Region, Regione, Category, Priority,
            IsOfficial, IsEnabled, isBuiltIn: true, ScheduleMode, IntervalMinutes, Notes, now);
        s.SetOptionsJson(OptionsJson);
        s.SetLicense(LicenseName, LicenseUrl, LicenseNotes);
        s.SetPolicies(RobotsPolicy, RobotsExceptionReason, UserAgentPolicy, UserAgentExceptionReason);
        s.SetMinDelayMs(MinDelayMs);
        return s;
    }
}
