using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.DTOs;

// Contratto API del livello connettori (design §5.2, esigenze UX docs/ux/fonti-spec.md §12.2).
// Enum serializzati come stringa (JsonStringEnumConverter sull'enum).

/// <summary>Maschera con "***" i valori di chiavi sensibili (apiKey, token, password, secret) dentro OptionsJson.</summary>
public static class SecretMask
{
    private static readonly string[] Needles = ["apikey", "api_key", "token", "password", "secret"];

    public static string? MaskOptionsJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return json;
        try
        {
            var node = System.Text.Json.Nodes.JsonNode.Parse(json);
            Mask(node);
            return node?.ToJsonString();
        }
        catch (System.Text.Json.JsonException)
        {
            return "***"; // non analizzabile: meglio non esporre nulla
        }
    }

    private static void Mask(System.Text.Json.Nodes.JsonNode? node)
    {
        switch (node)
        {
            case System.Text.Json.Nodes.JsonObject o:
                foreach (var key in o.Select(p => p.Key).ToList())
                {
                    if (Needles.Any(n => key.Contains(n, StringComparison.OrdinalIgnoreCase)) && o[key] is not null)
                        o[key] = "***";
                    else Mask(o[key]);
                }
                break;
            case System.Text.Json.Nodes.JsonArray a:
                foreach (var item in a) Mask(item);
                break;
        }
    }
}

public record DataSourceLicenseDto(string? Name, string? Url, string? Notes);

public record DataSourceLastRunDto(
    DateTime At, RunStatus Status, RunTrigger? Trigger, int Found, int Eligible, int New,
    int? DurationMs, string? Error);

/// <summary>
/// Superset additivo dei campi legacy di <see cref="SourceStatusDto"/> (name, region, url, isEnabled,
/// lastScrapedAt, errorCount, hasCustomScraper restano presenti con lo stesso significato).
/// </summary>
public record DataSourceDto(
    int Id,
    string Name,
    DataSourceKind Kind,
    string ConnectorType,
    string? BaseUrl,
    SourceRegion Region,
    string? Regione,
    string? Category,
    int Priority,
    bool IsOfficial,
    bool IsEnabled,
    ScheduleMode ScheduleMode,
    int? IntervalMinutes,
    string? CronExpression,
    DateTime? NextRunAt,
    /// <summary>Richiesta di run manuale in coda (non ancora presa in carico dal Worker).</summary>
    DateTime? ManualRunRequestedAt,
    DataSourceLicenseDto License,
    RobotsPolicy RobotsPolicy,
    string? RobotsExceptionReason,
    UserAgentPolicy UserAgentPolicy,
    string? UserAgentExceptionReason,
    DataSourceLastRunDto? LastRun,
    DateTime? LastSuccessAt,
    int ConsecutiveFailures,
    bool IsRunning,
    bool IsBuiltIn,
    SourceHealth Health,
    bool HasCustomScraper,
    /// <summary>Eventi PageChange non ancora rivisti.</summary>
    int PendingPageChanges,
    /// <summary>CallRicorrente collegata a questa fonte PageMonitor, se presente.</summary>
    int? CallRicorrenteId,
    // Solo dettaglio (GET /api/sources/{id}); null nella lista
    string? OptionsJson = null,
    string? Notes = null,
    int? MinDelayMs = null,
    // Alias legacy (SourceStatusDto)
    DateTime? LastScrapedAt = null,
    string? Url = null,
    int ErrorCount = 0)
{
    public static DataSourceDto FromEntity(
        DataSource s,
        SourceHealth health,
        bool hasCustomScraper = false,
        int pendingPageChanges = 0,
        int? callRicorrenteId = null,
        bool includeDetails = false) => new(
        s.Id, s.Name, s.Kind, s.ConnectorType, s.BaseUrl, s.Region, s.Regione, s.Category, s.Priority,
        s.IsOfficial, s.IsEnabled, s.ScheduleMode, s.IntervalMinutes, s.CronExpression, s.NextRunAt,
        s.ManualRunRequestedAt,
        new DataSourceLicenseDto(s.LicenseName, s.LicenseUrl, s.LicenseNotes),
        s.RobotsPolicy, s.RobotsExceptionReason, s.UserAgentPolicy, s.UserAgentExceptionReason,
        s.LastRunAt is { } at
            ? new DataSourceLastRunDto(at, s.LastRunStatus, s.LastRunTrigger, s.LastRunFound, s.LastRunEligible,
                s.LastRunNew, s.LastRunDurationMs, s.LastRunError)
            : null,
        s.LastSuccessAt, s.ConsecutiveFailures, s.RunningSince is not null, s.IsBuiltIn, health,
        hasCustomScraper, pendingPageChanges, callRicorrenteId,
        includeDetails ? SecretMask.MaskOptionsJson(s.OptionsJson) : null,
        includeDetails ? s.Notes : null,
        includeDetails ? s.MinDelayMs : null,
        s.LastSuccessAt, s.BaseUrl, s.ConsecutiveFailures);
}

/// <summary>Voce di GET /api/sources/{id}/runs (fino a 50).</summary>
public record DataSourceRunDto(
    int Id, DateTime StartedAt, DateTime? FinishedAt, RunTrigger Trigger, RunStatus Status,
    int Found, int Eligible, int New, int Merged, int Skipped, string? Error, int? DurationMs)
{
    public static DataSourceRunDto FromEntity(DataSourceRun r) => new(
        r.Id, r.StartedAt, r.FinishedAt, r.Trigger, r.Status,
        r.Found, r.Eligible, r.New, r.Merged, r.Skipped, r.Error, r.DurationMs);
}

/// <summary>Voce di GET /api/sources/page-changes e /api/sources/{id}/page-changes.</summary>
public record PageChangeEventDto(
    int Id, int DataSourceId, string SourceName, string Url, string? Title, DateTime DetectedAt, DateTime? ReviewedAt)
{
    public static PageChangeEventDto FromEntity(PageChangeEvent e, string sourceName) =>
        new(e.Id, e.DataSourceId, sourceName, e.Url, e.Title, e.DetectedAt, e.ReviewedAt);
}

/// <summary>Body di PUT /api/sources/page-changes/{id}.</summary>
public record ReviewPageChangeRequest(bool Reviewed);

/// <summary>Voce di GET /api/calls-ricorrenti (UX fonti-spec §8.3).</summary>
public record CallRicorrenteDto(
    int Id, string Name, string Category, string ApertureText, int? ApertureFromMonth, int? ApertureToMonth,
    Ricorrenza Recurrence, bool IsEstimate, string? Url, ProgettoTarget TargetProject, string? TargetNote,
    int? DataSourceId, DateTime? LastCheckedAt, DateTime? LastChangeDetectedAt, bool HasUnreviewedChange,
    DateTime? VerifiedAt, Reliability Reliability, string? Notes, string? Origin)
{
    public static CallRicorrenteDto FromEntity(CallRicorrente c, bool hasUnreviewedChange) => new(
        c.Id, c.Name, c.Category, c.ApertureText, c.ApertureFromMonth, c.ApertureToMonth,
        c.Recurrence, c.IsEstimate, c.Url, c.TargetProject, c.TargetNote,
        c.DataSourceId, c.LastCheckedAt, c.LastChangeDetectedAt, hasUnreviewedChange,
        c.VerifiedAt, c.Reliability, c.Notes, c.Origin);
}

/// <summary>Body di PUT /api/calls-ricorrenti/{id}.</summary>
public record UpdateCallRicorrenteRequest(string? ApertureText, string? Notes, Reliability? Reliability, DateTime? VerifiedAt);

/// <summary>Body di PUT /api/sources/{id}. Campi null = invariati.</summary>
public record UpdateDataSourceRequest(
    bool? IsEnabled, string? BaseUrl, ScheduleMode? ScheduleMode, int? IntervalMinutes, string? OptionsJson,
    RobotsPolicy? RobotsPolicy, string? RobotsExceptionReason,
    UserAgentPolicy? UserAgentPolicy, string? UserAgentExceptionReason,
    string? CronExpression = null);

/// <summary>Voce di GET /api/sources/health.</summary>
public record DataSourceHealthDto(
    int Id, string Name, DataSourceKind Kind, SourceHealth Health, DateTime? LastSuccessAt,
    int ConsecutiveFailures, int PendingPageChanges);

/// <summary>Risposta di POST /api/sources/{id}/run (202).</summary>
public record RunRequestedDto(string Message, DateTime ManualRunRequestedAt);
