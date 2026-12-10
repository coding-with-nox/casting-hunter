using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Scheduling;

/// <summary>Salute di una fonte (puro). Ordine: Disabled, NeverRun, Blocked, Failing, Stale, Ok.</summary>
public static class DataSourceHealthEvaluator
{
    public const int FailingThreshold = 3;

    public static SourceHealth Evaluate(DataSource s, DateTime now)
    {
        if (!s.IsEnabled) return SourceHealth.Disabled;
        if (s.LastRunAt is null && s.LastRunStatus == RunStatus.Never) return SourceHealth.NeverRun;
        if (s.LastRunStatus == RunStatus.Blocked) return SourceHealth.Blocked;
        if (s.ConsecutiveFailures >= FailingThreshold) return SourceHealth.Failing;
        if (s.IntervalMinutes is > 0 && s.ScheduleMode == ScheduleMode.Interval)
        {
            var limit = TimeSpan.FromMinutes(2.0 * s.IntervalMinutes.Value);
            if (s.LastSuccessAt is null || now - s.LastSuccessAt.Value > limit) return SourceHealth.Stale;
        }
        return SourceHealth.Ok;
    }
}
