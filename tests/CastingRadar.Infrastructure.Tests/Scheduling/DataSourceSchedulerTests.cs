using CastingRadar.Application.Connectors;
using CastingRadar.Application.Scheduling;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Tests.Connectors.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using static CastingRadar.Infrastructure.Tests.Connectors.Runtime.RuntimeTestHost;

namespace CastingRadar.Infrastructure.Tests.Scheduling;

public class DataSourceSchedulerTests
{
    private sealed class FixedRandom(int value) : Random
    {
        public override int Next(int minValue, int maxValue) => Math.Clamp(value, minValue, maxValue - 1);
    }

    private static DataSourceScheduler NewScheduler(RuntimeTestHost host, SchedulerOptions? options = null, int jitter = 30) =>
        new(host.Services.GetRequiredService<IServiceScopeFactory>(),
            options ?? new SchedulerOptions(), host.Clock, NullLogger<DataSourceScheduler>.Instance, new FixedRandom(jitter));

    private static async Task CycleAsync(DataSourceScheduler scheduler)
    {
        await scheduler.RunCycleAsync(CancellationToken.None);
        await IdleAsync(scheduler);
    }

    private static readonly System.Reflection.FieldInfo RunningField =
        typeof(DataSourceScheduler).GetField("_running", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;

    /// <summary>
    /// WaitIdleAsync attende i task, ma la rimozione da _running avviene in una continuation separata: senza
    /// attendere anche quella, il ciclo successivo puo' trovare la fonte ancora "in esecuzione" e saltarla.
    /// </summary>
    private static async Task IdleAsync(DataSourceScheduler scheduler)
    {
        await scheduler.WaitIdleAsync();
        var running = (System.Collections.IDictionary)RunningField.GetValue(scheduler)!;
        var spin = new SpinWait();
        while (running.Count > 0) spin.SpinOnce(sleep1Threshold: -1);
    }

    private static DateTime Utc(RuntimeTestHost host) => host.Clock.GetUtcNow().UtcDateTime;

    // ---- prima schedulazione ----

    [Fact]
    public async Task FirstCycle_AssignsInitialSchedule_WithJitter_AndDoesNotRunYet()
    {
        await using var host = await CreateAsync();
        var interval = await host.AddSourceAsync("Intervallo", interval: 60);
        var cron = await host.AddSourceAsync("Cron", mode: ScheduleMode.Cron, cron: "0 3 * * *");
        var manual = await host.AddSourceAsync("Manuale", mode: ScheduleMode.Manual);
        var scheduler = NewScheduler(host, jitter: 30);

        await CycleAsync(scheduler);

        Assert.Equal(Utc(host).AddMinutes(30), (await host.GetSourceAsync(interval)).NextRunAt);
        Assert.Equal(new DateTime(2026, 12, 10, 3, 0, 0, DateTimeKind.Utc), (await host.GetSourceAsync(cron)).NextRunAt);
        Assert.Null((await host.GetSourceAsync(manual)).NextRunAt);
        Assert.Equal(0, host.Connector.Calls);
    }

    [Fact]
    public async Task InitialSchedule_IsAssignedOnlyOnce()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync(interval: 60);
        var scheduler = NewScheduler(host, jitter: 30);

        await CycleAsync(scheduler);
        host.Clock.Advance(TimeSpan.FromMinutes(5));
        await CycleAsync(scheduler);

        Assert.Equal(new DateTime(2026, 12, 9, 12, 30, 0, DateTimeKind.Utc), (await host.GetSourceAsync(id)).NextRunAt);
    }

    // ---- run dovuti ----

    [Fact]
    public async Task DueSource_RunsOnSchedule_AndIsRescheduled()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync(interval: 60);
        host.Connector.Script = (_, _) => ScriptedConnector.Items(Bando("1"));
        var scheduler = NewScheduler(host, jitter: 30);
        await CycleAsync(scheduler);

        host.Clock.Advance(TimeSpan.FromMinutes(31));
        await CycleAsync(scheduler);

        var s = await host.GetSourceAsync(id);
        Assert.Equal(1, host.Connector.Calls);
        Assert.Equal(RunTrigger.Schedule, s.LastRunTrigger);
        Assert.Equal(RunStatus.Success, s.LastRunStatus);
        Assert.Equal(Utc(host).AddMinutes(60), s.NextRunAt);
        Assert.Equal(RunTrigger.Schedule, Assert.Single(host.Connector.Contexts).Trigger);
    }

    [Fact]
    public async Task NotYetDue_DoesNotRun()
    {
        await using var host = await CreateAsync();
        await host.AddSourceAsync(interval: 60, customize: s => s.SetNextRunAt(host.Clock.GetUtcNow().UtcDateTime.AddMinutes(10)));
        var scheduler = NewScheduler(host);

        await CycleAsync(scheduler);
        host.Clock.Advance(TimeSpan.FromMinutes(9));
        await CycleAsync(scheduler);

        Assert.Equal(0, host.Connector.Calls);
    }

    [Fact]
    public async Task DifferentFrequencies_AreHonouredIndependently()
    {
        await using var host = await CreateAsync();
        var past = host.Clock.GetUtcNow().UtcDateTime.AddMinutes(-1);
        var hourly = await host.AddSourceAsync("Oraria", interval: 60, customize: s => s.SetNextRunAt(past));
        var daily = await host.AddSourceAsync("Giornaliera", interval: 1440, customize: s => s.SetNextRunAt(past));
        host.Connector.Script = (_, _) => ScriptedConnector.Items();
        var scheduler = NewScheduler(host);
        int Count(string name) => host.Connector.Order.Count(n => n == name);

        await CycleAsync(scheduler);                                  // entrambe dovute
        Assert.Equal((1, 1), (Count("Oraria"), Count("Giornaliera")));

        host.Clock.Advance(TimeSpan.FromMinutes(61));
        await CycleAsync(scheduler);                                  // solo l'oraria
        Assert.Equal((2, 1), (Count("Oraria"), Count("Giornaliera")));

        host.Clock.Advance(TimeSpan.FromMinutes(30));
        await CycleAsync(scheduler);                                  // nessuna
        Assert.Equal((2, 1), (Count("Oraria"), Count("Giornaliera")));

        host.Clock.Advance(TimeSpan.FromHours(24));
        await CycleAsync(scheduler);                                  // entrambe
        Assert.Equal((3, 2), (Count("Oraria"), Count("Giornaliera")));

        Assert.Equal(Utc(host).AddMinutes(60), (await host.GetSourceAsync(hourly)).NextRunAt);
        Assert.Equal(Utc(host).AddMinutes(1440), (await host.GetSourceAsync(daily)).NextRunAt);
    }

    [Fact]
    public async Task DisabledSource_NeverRuns()
    {
        await using var host = await CreateAsync();
        await host.AddSourceAsync(enabled: false, customize: s => s.SetNextRunAt(host.Clock.GetUtcNow().UtcDateTime.AddMinutes(-5)));
        var scheduler = NewScheduler(host);

        await CycleAsync(scheduler);

        Assert.Equal(0, host.Connector.Calls);
    }

    [Fact]
    public async Task UnregisteredConnector_IsIgnored_WithoutRecordingAnError()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync(connectorType: "non-registrato",
            customize: s => s.SetNextRunAt(host.Clock.GetUtcNow().UtcDateTime.AddMinutes(-5)));
        var scheduler = NewScheduler(host);

        await CycleAsync(scheduler);

        var s = await host.GetSourceAsync(id);
        Assert.Equal(RunStatus.Never, s.LastRunStatus);
        Assert.Equal(0, s.ConsecutiveFailures);
        Assert.Empty(await host.GetRunsAsync(id));
    }

    [Fact]
    public async Task SourceWithValidLease_IsNotStartedAgain()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync(customize: s => s.SetNextRunAt(host.Clock.GetUtcNow().UtcDateTime.AddMinutes(-5)));
        await host.WithRepoAsync(async r => await r.TryAcquireLeaseAsync(id, "altro:1", Utc(host), TimeSpan.FromMinutes(30)));
        var scheduler = NewScheduler(host);

        await CycleAsync(scheduler);

        Assert.Equal(0, host.Connector.Calls);
    }

    // ---- backoff ----

    [Fact]
    public async Task FailingSource_IsRetriedWithExponentialBackoff()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync(interval: 60, customize: s => s.SetNextRunAt(host.Clock.GetUtcNow().UtcDateTime.AddMinutes(-1)));
        host.Connector.Script = (_, _) => ScriptedConnector.Throw(new ConnectorException(ConnectorFailureKind.Http, "HTTP 500"));
        var scheduler = NewScheduler(host);

        await CycleAsync(scheduler);                                              // fallimento 1 -> +60 min
        Assert.Equal(Utc(host).AddMinutes(60), (await host.GetSourceAsync(id)).NextRunAt);

        host.Clock.Advance(TimeSpan.FromMinutes(30));
        await CycleAsync(scheduler);                                              // ancora presto
        Assert.Equal(1, host.Connector.Calls);

        host.Clock.Advance(TimeSpan.FromMinutes(31));
        await CycleAsync(scheduler);                                              // fallimento 2 -> +120 min
        Assert.Equal(2, host.Connector.Calls);
        Assert.Equal(Utc(host).AddMinutes(120), (await host.GetSourceAsync(id)).NextRunAt);

        host.Clock.Advance(TimeSpan.FromMinutes(121));
        await CycleAsync(scheduler);                                              // fallimento 3 -> +240 min
        Assert.Equal(Utc(host).AddMinutes(240), (await host.GetSourceAsync(id)).NextRunAt);
        Assert.Equal(3, (await host.GetSourceAsync(id)).ConsecutiveFailures);
    }

    [Fact]
    public async Task BlockedSource_IsNotRetriedBefore24Hours()
    {
        await using var host = await CreateAsync();
        await host.AddSourceAsync(interval: 60, customize: s => s.SetNextRunAt(host.Clock.GetUtcNow().UtcDateTime.AddMinutes(-1)));
        host.Connector.Script = (_, _) => ScriptedConnector.Throw(new ConnectorException(ConnectorFailureKind.Blocked, "robots"));
        var scheduler = NewScheduler(host);

        await CycleAsync(scheduler);
        host.Clock.Advance(TimeSpan.FromHours(23));
        await CycleAsync(scheduler);
        Assert.Equal(1, host.Connector.Calls);

        host.Clock.Advance(TimeSpan.FromHours(2));
        await CycleAsync(scheduler);
        Assert.Equal(2, host.Connector.Calls);
    }

    // ---- run manuale ----

    [Fact]
    public async Task ManualRequest_OnManualModeSource_RunsWithManualTrigger_AndIsCleared()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync(mode: ScheduleMode.Manual,
            customize: s => s.RequestManualRun(host.Clock.GetUtcNow().UtcDateTime));
        host.Connector.Script = (_, _) => ScriptedConnector.Items(Bando("1"));
        var scheduler = NewScheduler(host);

        await CycleAsync(scheduler);

        var s = await host.GetSourceAsync(id);
        Assert.Equal(RunTrigger.Manual, s.LastRunTrigger);
        Assert.Null(s.ManualRunRequestedAt);
        Assert.Null(s.NextRunAt);
        Assert.Equal(RunTrigger.Manual, Assert.Single(host.Connector.Contexts).Trigger);

        await CycleAsync(scheduler);                                  // la richiesta e' consumata: nessun secondo run
        Assert.Equal(1, host.Connector.Calls);
    }

    [Fact]
    public async Task ManualRequest_OnScheduledSourceNotYetDue_RunsImmediately()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync(interval: 60, customize: s =>
        {
            s.SetNextRunAt(host.Clock.GetUtcNow().UtcDateTime.AddMinutes(45));
            s.RequestManualRun(host.Clock.GetUtcNow().UtcDateTime);
        });
        host.Connector.Script = (_, _) => ScriptedConnector.Items();
        var scheduler = NewScheduler(host);

        await CycleAsync(scheduler);

        Assert.Equal(RunTrigger.Manual, (await host.GetSourceAsync(id)).LastRunTrigger);
        Assert.Equal(Utc(host).AddMinutes(60), (await host.GetSourceAsync(id)).NextRunAt);
    }

    [Fact]
    public async Task ManualModeSource_WithoutRequest_NeverRuns()
    {
        await using var host = await CreateAsync();
        await host.AddSourceAsync(mode: ScheduleMode.Manual);
        var scheduler = NewScheduler(host);

        await CycleAsync(scheduler);
        host.Clock.Advance(TimeSpan.FromDays(30));
        await CycleAsync(scheduler);

        Assert.Equal(0, host.Connector.Calls);
    }

    // ---- cron ----

    [Fact]
    public async Task CronSource_RunsAtTheOccurrence_ThenSchedulesTheNext()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync(mode: ScheduleMode.Cron, cron: "0 3 * * *");
        host.Connector.Script = (_, _) => ScriptedConnector.Items();
        var scheduler = NewScheduler(host);

        await CycleAsync(scheduler);                                  // 12:00 del 9: prima occorrenza 03:00 del 10
        host.Clock.Advance(TimeSpan.FromHours(14));                   // 02:00
        await CycleAsync(scheduler);
        Assert.Equal(0, host.Connector.Calls);

        host.Clock.Advance(TimeSpan.FromHours(1.5));                  // 03:30
        await CycleAsync(scheduler);

        Assert.Equal(1, host.Connector.Calls);
        Assert.Equal(new DateTime(2026, 12, 11, 3, 0, 0, DateTimeKind.Utc), (await host.GetSourceAsync(id)).NextRunAt);
    }

    // ---- concorrenza e priorita' ----

    [Fact]
    public async Task MaxConcurrentRuns_LimitsParallelism()
    {
        await using var host = await CreateAsync();
        var past = host.Clock.GetUtcNow().UtcDateTime.AddMinutes(-1);
        for (var i = 0; i < 4; i++) await host.AddSourceAsync($"S{i}", priority: i, customize: s => s.SetNextRunAt(past));
        int current = 0, max = 0;
        host.Connector.Script = (_, _) => Track(() => Interlocked.Increment(ref current), () => Interlocked.Decrement(ref current), v => max = Math.Max(max, v));
        var scheduler = NewScheduler(host, new SchedulerOptions { MaxConcurrentRuns = 1 });

        await CycleAsync(scheduler);

        Assert.Equal(4, host.Connector.Calls);
        Assert.Equal(1, max);
    }

    [Fact]
    public async Task MaxConcurrentRuns_Two_AllowsTwoAtOnce_NotMore()
    {
        await using var host = await CreateAsync();
        var past = host.Clock.GetUtcNow().UtcDateTime.AddMinutes(-1);
        for (var i = 0; i < 4; i++) await host.AddSourceAsync($"S{i}", customize: s => s.SetNextRunAt(past));
        int current = 0, max = 0;
        host.Connector.Script = (_, _) => Track(() => Interlocked.Increment(ref current), () => Interlocked.Decrement(ref current), v => max = Math.Max(max, v));
        var scheduler = NewScheduler(host, new SchedulerOptions { MaxConcurrentRuns = 2 });

        await CycleAsync(scheduler);

        Assert.Equal(4, host.Connector.Calls);
        Assert.InRange(max, 1, 2);
    }

    private static async IAsyncEnumerable<ConnectorItem> Track(Func<int> enter, Func<int> exit, Action<int> observe)
    {
        observe(enter());
        await Task.Delay(50);
        exit();
        yield break;
    }

    [Fact]
    public async Task RunningSource_IsNotStartedTwiceAcrossCycles()
    {
        await using var host = await CreateAsync();
        await host.AddSourceAsync(customize: s => s.SetNextRunAt(host.Clock.GetUtcNow().UtcDateTime.AddMinutes(-1)));
        var gate = new TaskCompletionSource();
        host.Connector.Script = (_, _) => Wait(gate.Task);
        var scheduler = NewScheduler(host);

        await scheduler.RunCycleAsync(CancellationToken.None);
        while (host.Connector.Calls == 0) await Task.Delay(10);
        await scheduler.RunCycleAsync(CancellationToken.None);       // ancora in esecuzione: nessun secondo avvio
        gate.SetResult();
        await IdleAsync(scheduler);

        Assert.Equal(1, host.Connector.Calls);
    }

    private static async IAsyncEnumerable<ConnectorItem> Wait(Task gate)
    {
        await gate;
        yield break;
    }

    [Fact]
    public async Task ConnectorCrash_DoesNotStopTheOtherRuns()
    {
        await using var host = await CreateAsync();
        var past = host.Clock.GetUtcNow().UtcDateTime.AddMinutes(-1);
        var bad = await host.AddSourceAsync("Rotta", priority: 1, customize: s => s.SetNextRunAt(past));
        var good = await host.AddSourceAsync("Buona", priority: 2, customize: s => s.SetNextRunAt(past));
        host.Connector.Script = (ctx, _) => ctx.Source.Name == "Rotta"
            ? ScriptedConnector.Throw(new InvalidOperationException("crash"))
            : ScriptedConnector.Items(Bando("1"));
        var scheduler = NewScheduler(host);

        await CycleAsync(scheduler);

        Assert.Equal(RunStatus.Error, (await host.GetSourceAsync(bad)).LastRunStatus);
        Assert.Equal(RunStatus.Success, (await host.GetSourceAsync(good)).LastRunStatus);
    }
}
