using System.Collections.Concurrent;
using CastingRadar.Application.Connectors;
using CastingRadar.Application.Connectors.Runtime;
using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Application.Scheduling;

/// <summary>
/// Cuore dello scheduler (usato dal BackgroundService del Worker): ogni ciclo assegna la prima schedulazione
/// (con jitter) alle fonti non pianificate e avvia i run delle fonti dovute o con richiesta manuale, ordinate per
/// Priority, con concorrenza limitata. Ogni run ha il proprio scope DI. Il lease evita sovrapposizioni tra processi.
/// Fonti il cui connettore non e' registrato sono ignorate (log), senza segnare errori.
/// </summary>
public sealed class DataSourceScheduler(
    IServiceScopeFactory scopeFactory,
    SchedulerOptions options,
    TimeProvider clock,
    ILogger<DataSourceScheduler> logger,
    Random? random = null)
{
    private readonly SemaphoreSlim _slots = new(Math.Max(1, options.MaxConcurrentRuns));
    private readonly ConcurrentDictionary<int, Task> _running = new();

    /// <summary>Un ciclo di polling. Restituisce dopo aver avviato i run (non li attende: vedi <see cref="WaitIdleAsync"/>).</summary>
    public async Task RunCycleAsync(CancellationToken ct)
    {
        List<(int Id, string Name, RunTrigger Trigger)> toRun = [];
        using (var scope = scopeFactory.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IDataSourceRepository>();
            var registry = scope.ServiceProvider.GetRequiredService<ConnectorRegistry>();
            var now = clock.GetUtcNow().UtcDateTime;

            foreach (var s in await repo.GetUnscheduledAsync(ct))
            {
                s.SetNextRunAt(NextRunCalculator.Initial(s, now, options.MaxStartupJitterMinutes, random));
                await repo.UpdateAsync(s, ct);
            }

            foreach (var s in await repo.GetDueAsync(now, TimeSpan.FromMinutes(options.MaxRunMinutes), ct))
            {
                if (_running.ContainsKey(s.Id)) continue;
                if (!registry.TryGet(s.ConnectorType, out _))
                {
                    logger.LogDebug("Fonte {Name}: connettore '{Type}' non registrato, ignorata", s.Name, s.ConnectorType);
                    continue;
                }
                toRun.Add((s.Id, s.Name, s.ManualRunRequestedAt is not null ? RunTrigger.Manual : RunTrigger.Schedule));
            }
        }

        foreach (var (id, name, trigger) in toRun)
        {
            // Il task parte solo dopo la registrazione in _running: la rimozione (nel finally di ExecuteAsync)
            // non puo' quindi precedere l'inserimento.
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var task = Task.Run(async () =>
            {
                if (await gate.Task) await ExecuteAsync(id, name, trigger, ct);
            }, CancellationToken.None);
            gate.SetResult(_running.TryAdd(id, task));
        }
    }

    /// <summary>Attende il termine dei run avviati (test, shutdown).</summary>
    public Task WaitIdleAsync() => Task.WhenAll(_running.Values.ToArray());

    private async Task ExecuteAsync(int id, string name, RunTrigger trigger, CancellationToken ct)
    {
        try
        {
            await _slots.WaitAsync(ct);
            try
            {
                using var scope = scopeFactory.CreateScope();
                var runner = scope.ServiceProvider.GetRequiredService<DataSourceRunner>();
                var result = await runner.RunAsync(id, trigger, ct);
                logger.LogInformation("Run {Name}: {Status} found={Found} new={New} {Error}",
                    name, result.Status, result.Found, result.New, result.Error);
            }
            finally { _slots.Release(); }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex)
        {
            logger.LogError(ex, "Run di {Name} fallito", name);
        }
        finally
        {
            _running.TryRemove(id, out _);
        }
    }
}
