using CastingRadar.Application.Scheduling;

namespace CastingRadar.Worker;

/// <summary>
/// Sostituisce ScrapeJob: ogni Scheduler:PollSeconds esegue un ciclo di <see cref="DataSourceScheduler"/>
/// (frequenza e policy per fonte da DataSource, run manuali richiesti dall'API).
/// </summary>
public sealed class DataSourceSchedulerService(
    DataSourceScheduler scheduler, SchedulerOptions options, ILogger<DataSourceSchedulerService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var poll = TimeSpan.FromSeconds(Math.Max(5, options.PollSeconds));
        logger.LogInformation("DataSourceSchedulerService avviato (poll {Poll}s, concorrenza {Max})",
            poll.TotalSeconds, options.MaxConcurrentRuns);
        try
        {
            using var timer = new PeriodicTimer(poll);
            do
            {
                try { await scheduler.RunCycleAsync(stoppingToken); }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Ciclo scheduler fallito");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) { }
        finally
        {
            await scheduler.WaitIdleAsync();
        }
    }
}
