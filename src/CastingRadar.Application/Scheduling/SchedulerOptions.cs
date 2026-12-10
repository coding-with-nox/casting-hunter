namespace CastingRadar.Application.Scheduling;

/// <summary>Sezione di configurazione "Scheduler" (Worker e API).</summary>
public sealed class SchedulerOptions
{
    public const string SectionName = "Scheduler";

    /// <summary>Ogni quanti secondi il Worker cerca fonti da eseguire.</summary>
    public int PollSeconds { get; set; } = 30;
    public int MaxConcurrentRuns { get; set; } = 2;
    /// <summary>Durata massima di un run; oltre, il lease e' considerato scaduto.</summary>
    public int MaxRunMinutes { get; set; } = 30;
    /// <summary>Intervallo minimo accettato dall'API per ScheduleMode=Interval.</summary>
    public int MinIntervalMinutes { get; set; } = 60;
    /// <summary>Massimo jitter della prima schedulazione (distribuisce il carico del primo deploy).</summary>
    public int MaxStartupJitterMinutes { get; set; } = 60;
    /// <summary>Tetto del ritardo dopo fallimenti ripetuti.</summary>
    public int MaxBackoffDays { get; set; } = 7;
}
