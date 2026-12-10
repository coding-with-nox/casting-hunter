using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Cronos;

namespace CastingRadar.Application.Scheduling;

/// <summary>Calcolo puro del prossimo run (design §5.1). Cron: 5 campi standard, in UTC.</summary>
public static class NextRunCalculator
{
    public static bool IsValidCron(string? expression)
    {
        if (string.IsNullOrWhiteSpace(expression)) return false;
        try { CronExpression.Parse(expression.Trim(), CronFormat.Standard); return true; }
        catch (CronFormatException) { return false; }
    }

    /// <summary>Prima schedulazione: now + jitter in [0, min(intervallo, maxJitter)] minuti. Cron: prossima occorrenza.</summary>
    public static DateTime? Initial(DataSource s, DateTime now, int maxJitterMinutes, Random? rng = null)
    {
        switch (s.ScheduleMode)
        {
            case ScheduleMode.Interval when s.IntervalMinutes is > 0:
                var cap = Math.Min(s.IntervalMinutes.Value, Math.Max(0, maxJitterMinutes));
                var jitter = cap == 0 ? 0 : (rng ?? Random.Shared).Next(0, cap + 1);
                return now.AddMinutes(jitter);
            case ScheduleMode.Cron:
                return CronNext(s.CronExpression, now);
            default:
                return null;
        }
    }

    /// <summary>
    /// Dopo un run. Successo: now + intervallo. Errore: intervallo * min(2^(fallimenti-1), 8), tetto maxBackoffDays.
    /// Blocked: almeno 24 h. Manual: null. <paramref name="consecutiveFailures"/> include il run appena concluso.
    /// </summary>
    public static DateTime? AfterRun(DataSource s, RunStatus status, int consecutiveFailures, DateTime now, int maxBackoffDays = 7)
    {
        if (s.ScheduleMode == ScheduleMode.Manual) return null;
        var failed = status is RunStatus.Error or RunStatus.Blocked;
        DateTime? next;
        if (s.ScheduleMode == ScheduleMode.Cron)
        {
            next = CronNext(s.CronExpression, now);
        }
        else
        {
            var minutes = s.IntervalMinutes ?? 1440;
            if (failed)
            {
                var factor = Math.Min(Math.Pow(2, Math.Max(0, consecutiveFailures - 1)), 8);
                minutes = (int)Math.Min(minutes * factor, maxBackoffDays * 24 * 60.0);
            }
            next = now.AddMinutes(minutes);
        }
        if (status == RunStatus.Blocked && (next is null || next < now.AddHours(24))) next = now.AddHours(24);
        return next;
    }

    /// <summary>Dopo modifica di pianificazione da API.</summary>
    public static DateTime? Reschedule(DataSource s, DateTime now) => s.ScheduleMode switch
    {
        ScheduleMode.Interval when s.IntervalMinutes is > 0 => now.AddMinutes(s.IntervalMinutes.Value),
        ScheduleMode.Cron => CronNext(s.CronExpression, now),
        _ => null,
    };

    private static DateTime? CronNext(string? expression, DateTime now)
    {
        if (!IsValidCron(expression)) return null;
        var from = DateTime.SpecifyKind(now, DateTimeKind.Utc);
        return CronExpression.Parse(expression!.Trim(), CronFormat.Standard).GetNextOccurrence(from, TimeZoneInfo.Utc);
    }
}
