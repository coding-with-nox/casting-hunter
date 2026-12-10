using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Entities;

/// <summary>Storico run di una fonte (ultimi 50, purge nel runner).</summary>
public class DataSourceRun
{
    public int Id { get; private set; }
    public int DataSourceId { get; private set; }
    public DateTime StartedAt { get; private set; }
    public DateTime? FinishedAt { get; private set; }
    public RunTrigger Trigger { get; private set; }
    public RunStatus Status { get; private set; }
    public int Found { get; private set; }
    public int Eligible { get; private set; }
    public int New { get; private set; }
    public int Merged { get; private set; }
    public int Skipped { get; private set; }
    public string? Error { get; private set; }
    public int? DurationMs { get; private set; }

    private DataSourceRun() { }

    public static DataSourceRun Start(int dataSourceId, RunTrigger trigger, DateTime now) =>
        new() { DataSourceId = dataSourceId, Trigger = trigger, StartedAt = Utc(now), Status = RunStatus.Running };

    public void Finish(
        RunStatus status, DateTime now, int found, int eligible, int newCount, int merged, int skipped, string? error)
    {
        var end = Utc(now);
        FinishedAt = end;
        Status = status;
        Found = found; Eligible = eligible; New = newCount; Merged = merged; Skipped = skipped;
        Error = error is { Length: > 500 } ? error[..500] : error;
        DurationMs = (int)Math.Min(int.MaxValue, Math.Max(0, (end - StartedAt).TotalMilliseconds));
    }

    private static DateTime Utc(DateTime d) => d.Kind == DateTimeKind.Utc ? d : DateTime.SpecifyKind(d, DateTimeKind.Utc);
}
