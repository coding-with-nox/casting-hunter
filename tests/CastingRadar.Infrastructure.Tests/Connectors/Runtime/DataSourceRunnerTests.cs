using CastingRadar.Application.Connectors;
using CastingRadar.Application.Connectors.Runtime;
using CastingRadar.Application.Interfaces;
using CastingRadar.Application.Scheduling;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static CastingRadar.Infrastructure.Tests.Connectors.Runtime.RuntimeTestHost;

namespace CastingRadar.Infrastructure.Tests.Connectors.Runtime;

public class DataSourceRunnerTests
{
    private static Task<DataSourceRunResult> RunAsync(
        RuntimeTestHost host, int id, RunTrigger trigger = RunTrigger.Schedule, CancellationToken ct = default)
    {
        var scope = host.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<DataSourceRunner>().RunAsync(id, trigger, ct);
    }

    // ---- successo e conteggi ----

    [Fact]
    public async Task Success_PersistsBandi_UpdatesSourceAndHistory()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync(interval: 120);
        host.Connector.Script = (_, _) => ScriptedConnector.Items(Bando("1"), Bando("2"), Bando("3"));

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Success, result.Status);
        Assert.Equal(3, result.Found);
        Assert.Equal(3, result.New);
        Assert.Equal(0, result.Skipped);
        Assert.Null(result.Error);
        Assert.Equal(3, await host.CountBandiAsync());

        var s = await host.GetSourceAsync(id);
        var now = host.Clock.GetUtcNow().UtcDateTime;
        Assert.Equal(RunStatus.Success, s.LastRunStatus);
        Assert.Equal(RunTrigger.Schedule, s.LastRunTrigger);
        Assert.Equal(3, s.LastRunFound);
        Assert.Equal(3, s.LastRunNew);
        Assert.Equal(now, s.LastSuccessAt);
        Assert.Equal(0, s.ConsecutiveFailures);
        Assert.Equal(now.AddMinutes(120), s.NextRunAt);
        Assert.Null(s.RunningSince);
        Assert.Null(s.RunningBy);

        var run = Assert.Single(await host.GetRunsAsync(id));
        Assert.Equal(RunStatus.Success, run.Status);
        Assert.Equal(3, run.Found);
        Assert.Equal(3, run.New);
        Assert.NotNull(run.FinishedAt);
    }

    [Fact]
    public async Task SecondRun_WithSameItems_IsIdempotent_NewIsZero()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.Items(Bando("1", "ext-1"), Bando("2", "ext-2"));

        var first = await RunAsync(host, id);
        host.Clock.Advance(TimeSpan.FromHours(2));
        var second = await RunAsync(host, id);

        Assert.Equal(2, first.New);
        Assert.Equal(RunStatus.Success, second.Status);
        Assert.Equal(2, second.Found);
        Assert.Equal(0, second.New);
        Assert.Equal(2, second.Skipped);
        Assert.Equal(2, await host.CountBandiAsync());
        Assert.Equal(2, (await host.GetRunsAsync(id)).Count);
    }

    [Fact]
    public async Task DuplicatesWithinTheSameRun_AreSkipped()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.Items(Bando("1", "same"), Bando("1", "same"));

        var result = await RunAsync(host, id);

        Assert.Equal(1, result.New);
        Assert.Equal(1, result.Skipped);
        Assert.Equal(2, result.Found);
    }

    [Fact]
    public async Task InvalidBandi_AreSkipped_NotFailures()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.Items(
            Bando("1"),
            new BandoCandidate("", "https://example.org/x", "senza titolo"),
            new BandoCandidate("Senza url", "non-un-url", "corpo"));

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Success, result.Status);
        Assert.Equal(3, result.Found);
        Assert.Equal(1, result.New);
        Assert.Equal(2, result.Skipped);
    }

    [Fact]
    public async Task EmptyRun_IsSuccess_WithZeroCounts()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.Items();

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Success, result.Status);
        Assert.Equal(0, result.Found);
        Assert.Equal(0, result.New);
    }

    // ---- lead ----

    [Fact]
    public async Task Leads_AreBatched_Merged_AndNaturalPersonsSkipped()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.Items(
            Lead("Teatro Uno", "01234567890", signal: "gara 1"),
            Lead("Teatro Uno", "01234567890", signal: "gara 2"),         // stesso ente: fuso nel run
            Lead("Teatro Due", "09876543210"),
            Lead("Mario Rossi", "RSSMRA80A01H501U"));                    // persona fisica: mai inviata

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Success, result.Status);
        Assert.Equal(4, result.Found);
        Assert.Equal(3, result.Eligible);     // 3 accettati dal batcher (2 + 1)
        Assert.Equal(2, result.New);          // 2 enti distinti creati nel CRM
        Assert.Equal(0, result.Merged);
        Assert.Equal(1, result.Skipped);
        Assert.Equal(2, host.Leads.Submissions.Count);
        var uno = host.Leads.Submissions.Single(l => l.Candidate.Denominazione == "Teatro Uno");
        Assert.Equal(2, uno.Candidate.Signals!.Count);
        Assert.Equal(id, uno.Provenance.DataSourceId);
    }

    [Fact]
    public async Task Leads_SecondRun_AreMergedNotNew()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.Items(Lead("Teatro Uno"), Lead("Teatro Due", "09876543210"));

        await RunAsync(host, id);
        host.Clock.Advance(TimeSpan.FromHours(2));
        var second = await RunAsync(host, id);

        Assert.Equal(0, second.New);
        Assert.Equal(2, second.Merged);
    }

    [Fact]
    public async Task Leads_AllowNaturalPersonsOption_LetsThemThrough()
    {
        await using var host = await CreateAsync();
        host.Leads.RejectNaturalPersons = false;
        var id = await host.AddSourceAsync(optionsJson: """{"allowNaturalPersons":true}""");
        host.Connector.Script = (_, _) => ScriptedConnector.Items(Lead("Mario Rossi", "RSSMRA80A01H501U"));

        var result = await RunAsync(host, id);

        Assert.Equal(1, result.New);
    }

    // ---- page change ----

    [Fact]
    public async Task PageChange_BaselineCreatesNoEvent_ChangeCreatesOne()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.Items(new PageChange("https://example.org/p", null, "h1", "Titolo", true));
        var baseline = await RunAsync(host, id);

        host.Connector.Script = (_, _) => ScriptedConnector.Items(new PageChange("https://example.org/p", "h1", "h2", "Titolo", false));
        var changed = await RunAsync(host, id);

        Assert.Equal(0, baseline.New);
        Assert.Equal(1, baseline.Skipped);
        Assert.Equal(1, changed.New);
        using var scope = host.Services.CreateScope();
        var events = await scope.ServiceProvider.GetRequiredService<IPageChangeEventRepository>().ListAsync(id);
        var ev = Assert.Single(events);
        Assert.Equal("h2", ev.Event.NewHash);
        Assert.Null(ev.Event.ReviewedAt);
    }

    // ---- checkpoint ----

    [Fact]
    public async Task Checkpoint_IsPersisted_AndPassedToTheNextRun_WithSinceUtc()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.Items(Bando("1"), new ConnectorCheckpoint("""{"cursor":42}"""));

        await RunAsync(host, id);
        var firstRunAt = host.Clock.GetUtcNow().UtcDateTime;
        host.Clock.Advance(TimeSpan.FromHours(3));
        host.Connector.Script = (_, _) => ScriptedConnector.Items();
        await RunAsync(host, id);

        Assert.Equal("""{"cursor":42}""", (await host.GetSourceAsync(id)).StateJson);
        Assert.Null(host.Connector.Contexts[0].StateJson);
        Assert.Null(host.Connector.Contexts[0].SinceUtc);
        Assert.Equal("""{"cursor":42}""", host.Connector.Contexts[1].StateJson);
        Assert.Equal(firstRunAt, host.Connector.Contexts[1].SinceUtc);
    }

    [Fact]
    public async Task Checkpoint_IsKept_EvenWhenTheRunEndsPartial()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.ItemsThenThrow(
            new ConnectorException(ConnectorFailureKind.Http, "HTTP 500"), Bando("1"), new ConnectorCheckpoint("pagina-1"));

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Partial, result.Status);
        Assert.Equal("pagina-1", (await host.GetSourceAsync(id)).StateJson);
    }

    [Fact]
    public async Task ContextCarriesSourceInfo_AndTrigger()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync("Fonte Contesto", optionsJson: """{"x":1}""");
        host.Connector.Script = (_, _) => ScriptedConnector.Items();

        await RunAsync(host, id, RunTrigger.Manual);

        var ctx = Assert.Single(host.Connector.Contexts);
        Assert.Equal("Fonte Contesto", ctx.Source.Name);
        Assert.Equal("""{"x":1}""", ctx.Source.OptionsJson);
        Assert.Equal(RunTrigger.Manual, ctx.Trigger);
        Assert.Same(host.Fetcher, ctx.Http);
    }

    // ---- errori e Partial ----

    [Fact]
    public async Task ConnectorError_BeforeAnyItem_IsError_WithBackoff()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync(interval: 60);
        host.Connector.Script = (_, _) => ScriptedConnector.Throw(new ConnectorException(ConnectorFailureKind.Http, "HTTP 404"));

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Error, result.Status);
        Assert.Equal("HTTP 404", result.Error);
        var s = await host.GetSourceAsync(id);
        var now = host.Clock.GetUtcNow().UtcDateTime;
        Assert.Equal(RunStatus.Error, s.LastRunStatus);
        Assert.Equal("HTTP 404", s.LastRunError);
        Assert.Equal(1, s.ConsecutiveFailures);
        Assert.Null(s.LastSuccessAt);
        Assert.Equal(now.AddMinutes(60), s.NextRunAt);          // 1 fallimento: intervallo x 1
        Assert.Equal(SourceHealth.Stale, DataSourceHealthEvaluator.Evaluate(s, now)); // mai riuscita, ma sotto la soglia Failing
    }

    [Fact]
    public async Task RepeatedErrors_BackOffExponentially_WithCap()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync(interval: 60);
        host.Connector.Script = (_, _) => ScriptedConnector.Throw(new ConnectorException(ConnectorFailureKind.Http, "HTTP 500"));
        var expectedFactors = new[] { 1, 2, 4, 8, 8 };

        foreach (var factor in expectedFactors)
        {
            await RunAsync(host, id);
            var s = await host.GetSourceAsync(id);
            Assert.Equal(host.Clock.GetUtcNow().UtcDateTime.AddMinutes(60 * factor), s.NextRunAt);
            host.Clock.Advance(TimeSpan.FromHours(10));
        }

        Assert.Equal(SourceHealth.Failing, DataSourceHealthEvaluator.Evaluate(await host.GetSourceAsync(id), host.Clock.GetUtcNow().UtcDateTime));
    }

    [Fact]
    public async Task Success_AfterFailures_ResetsCounter()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.Throw(new ConnectorException(ConnectorFailureKind.Http, "HTTP 500"));
        await RunAsync(host, id);
        await RunAsync(host, id);
        host.Connector.Script = (_, _) => ScriptedConnector.Items(Bando("1"));

        await RunAsync(host, id);

        var s = await host.GetSourceAsync(id);
        Assert.Equal(0, s.ConsecutiveFailures);
        Assert.Equal(RunStatus.Success, s.LastRunStatus);
    }

    [Fact]
    public async Task ErrorAfterItems_IsPartial_AndKeepsWhatWasIngested()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.ItemsThenThrow(
            new ConnectorException(ConnectorFailureKind.Timeout, "Timeout"), Bando("1"), Bando("2"));

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Partial, result.Status);
        Assert.Equal("Timeout", result.Error);
        Assert.Equal(2, result.New);
        Assert.Equal(2, await host.CountBandiAsync());
        var s = await host.GetSourceAsync(id);
        Assert.Equal(0, s.ConsecutiveFailures);                  // Partial non conta come fallimento
        Assert.NotNull(s.LastSuccessAt);
        Assert.Equal("Timeout", s.LastRunError);
        Assert.Equal(RunStatus.Partial, (await host.GetRunsAsync(id)).Single().Status);
    }

    [Fact]
    public async Task PartialLeads_AreStillFlushedToTheSink()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.ItemsThenThrow(
            new ConnectorException(ConnectorFailureKind.Http, "HTTP 502"), Lead("Teatro Uno"));

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Partial, result.Status);
        Assert.Equal(1, result.New);
        Assert.Single(host.Leads.Submissions);
    }

    [Fact]
    public async Task UnexpectedException_BecomesError_NeverThrows()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.Throw(new InvalidOperationException("bug nel connettore"));

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Error, result.Status);
        Assert.Equal("bug nel connettore", result.Error);
        Assert.Null((await host.GetSourceAsync(id)).RunningSince);
    }

    [Fact]
    public async Task UnexpectedException_AfterItems_IsPartial()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.ItemsThenThrow(new InvalidOperationException("boom"), Bando("1"));

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Partial, result.Status);
        Assert.Equal(1, result.New);
    }

    [Fact]
    public async Task LongErrorMessage_IsTruncated()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.Throw(new InvalidOperationException(new string('e', 1000)));

        var result = await RunAsync(host, id);

        Assert.Equal(DataSource_MaxErrorLength, result.Error!.Length);
    }

    private const int DataSource_MaxErrorLength = CastingRadar.Domain.Entities.DataSource.MaxErrorLength;

    [Fact]
    public async Task BlockedByRobots_IsBlocked_AndWaitsAtLeast24Hours()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync(interval: 60);
        host.Connector.Script = (_, _) => ScriptedConnector.Throw(new ConnectorException(ConnectorFailureKind.Blocked, "Bloccato da robots.txt (example.org)"));

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Blocked, result.Status);
        var s = await host.GetSourceAsync(id);
        var now = host.Clock.GetUtcNow().UtcDateTime;
        Assert.Equal(1, s.ConsecutiveFailures);
        Assert.True(s.NextRunAt >= now.AddHours(24));
        Assert.Equal(SourceHealth.Blocked, DataSourceHealthEvaluator.Evaluate(s, now));
    }

    [Fact]
    public async Task BlockedAfterItems_IsStillBlocked_NotPartial()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.ItemsThenThrow(
            new ConnectorException(ConnectorFailureKind.Blocked, "Bloccato"), Bando("1"));

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Blocked, result.Status);
        Assert.Equal(1, result.New); // quanto emesso e' comunque salvato
    }

    [Fact]
    public async Task UnregisteredConnectorType_IsError()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync(connectorType: "tipo-inesistente");

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Error, result.Status);
        Assert.Contains("non registrato", result.Error);
        Assert.Equal(0, host.Connector.Calls);
    }

    [Fact]
    public async Task InvalidOptions_AreError_WithoutFetching()
    {
        await using var host = await CreateAsync();
        host.Connector.OnValidate = _ => throw new ConnectorException(ConnectorFailureKind.Config, "Opzioni non valide: urls");
        var id = await host.AddSourceAsync(optionsJson: "{}");

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Error, result.Status);
        Assert.Equal("Opzioni non valide: urls", result.Error);
        Assert.Equal(0, host.Connector.Calls);
    }

    [Fact]
    public async Task InternalTimeout_WithoutItems_IsError_Timeout()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        // cancellazione non richiesta dal chiamante (es. timeout interno): per il runner e' "Timeout"
        host.Connector.Script = (_, _) => ScriptedConnector.Throw(new TaskCanceledException());

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Error, result.Status);
        Assert.Equal("Timeout", result.Error);
    }

    [Fact]
    public async Task InternalTimeout_AfterItems_IsPartial()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.ItemsThenThrow(new TaskCanceledException(), Bando("1"));

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Partial, result.Status);
        Assert.Equal("Timeout", result.Error);
        Assert.Equal(1, result.New);
    }

    [Fact]
    public async Task Cancellation_Propagates_AndReleasesTheLease()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        using var cts = new CancellationTokenSource();
        host.Connector.Script = (_, ct) => CancelThenWait(cts, ct);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync(host, id, ct: cts.Token));

        var s = await host.GetSourceAsync(id);
        Assert.Null(s.RunningSince);
        Assert.Null(s.RunningBy);
    }

    private static async IAsyncEnumerable<ConnectorItem> CancelThenWait(
        CancellationTokenSource cts, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        await cts.CancelAsync();
        await Task.Delay(Timeout.Infinite, ct);
        yield break;
    }

    // ---- lease ----

    [Fact]
    public async Task LeaseHeldByAnotherRun_IsSkipped_ConnectorNotInvoked()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        var now = host.Clock.GetUtcNow().UtcDateTime;
        Assert.True(await host.WithRepoAsync(async r => await r.TryAcquireLeaseAsync(id, "altro-processo:1", now, TimeSpan.FromMinutes(30))));
        host.Connector.Script = (_, _) => ScriptedConnector.Items(Bando("1"));

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Skipped, result.Status);
        Assert.Equal(0, host.Connector.Calls);
        Assert.Equal(0, await host.CountBandiAsync());
        var s = await host.GetSourceAsync(id);
        Assert.Equal("altro-processo:1", s.RunningBy);            // il lease dell'altro non e' toccato
        Assert.Equal(RunStatus.Never, s.LastRunStatus);
        var run = Assert.Single(await host.GetRunsAsync(id));
        Assert.Equal(RunStatus.Skipped, run.Status);
    }

    [Fact]
    public async Task ExpiredLease_IsTakenOver()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        var past = host.Clock.GetUtcNow().UtcDateTime.AddMinutes(-31);
        await host.WithRepoAsync(async r => await r.TryAcquireLeaseAsync(id, "morto:1", past, TimeSpan.FromMinutes(30)));
        host.Connector.Script = (_, _) => ScriptedConnector.Items(Bando("1"));

        var result = await RunAsync(host, id);

        Assert.Equal(RunStatus.Success, result.Status);
        Assert.Null((await host.GetSourceAsync(id)).RunningBy);
    }

    [Fact]
    public async Task Lease_IsHeldDuringTheRun_AndReleasedAfter()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        DateTime? runningDuring = null;
        host.Connector.Script = (_, _) => CaptureLease(host, id, v => runningDuring = v);

        await RunAsync(host, id);

        Assert.NotNull(runningDuring);
        Assert.Null((await host.GetSourceAsync(id)).RunningSince);
    }

    private static async IAsyncEnumerable<ConnectorItem> CaptureLease(RuntimeTestHost host, int id, Action<DateTime?> set)
    {
        set((await host.GetSourceAsync(id)).RunningSince);
        await Task.Yield();
        yield break;
    }

    [Fact]
    public async Task TwoConcurrentRuns_OnlyOneExecutes()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        var gate = new TaskCompletionSource();
        host.Connector.Script = (_, _) => WaitGate(gate.Task);

        var first = RunAsync(host, id);
        while (host.Connector.Calls == 0) await Task.Delay(10);
        var second = await RunAsync(host, id);
        gate.SetResult();
        var firstResult = await first;

        Assert.Equal(RunStatus.Skipped, second.Status);
        Assert.Equal(RunStatus.Success, firstResult.Status);
        Assert.Equal(1, host.Connector.Calls);
    }

    private static async IAsyncEnumerable<ConnectorItem> WaitGate(Task gate)
    {
        await gate;
        yield return Bando("gate");
    }

    // ---- richiesta manuale ----

    [Fact]
    public async Task ManualRequest_IsConsumed_WhenTheRunStarts()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        await host.WithRepoAsync(async r =>
        {
            var s = (await r.GetByIdAsync(id))!;
            s.RequestManualRun(host.Clock.GetUtcNow().UtcDateTime);
            await r.UpdateAsync(s);
            return 0;
        });
        host.Connector.Script = (_, _) => ScriptedConnector.Items();

        await RunAsync(host, id, RunTrigger.Manual);

        var after = await host.GetSourceAsync(id);
        Assert.Null(after.ManualRunRequestedAt);
        Assert.Equal(RunTrigger.Manual, after.LastRunTrigger);
    }

    [Fact]
    public async Task ManualMode_Source_HasNoNextRunAfterTheRun()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync(mode: ScheduleMode.Manual);
        host.Connector.Script = (_, _) => ScriptedConnector.Items();

        await RunAsync(host, id, RunTrigger.Manual);

        Assert.Null((await host.GetSourceAsync(id)).NextRunAt);
    }

    [Fact]
    public async Task CronSource_NextRunIsTheNextOccurrence()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync(mode: ScheduleMode.Cron, cron: "0 3 * * *");
        host.Connector.Script = (_, _) => ScriptedConnector.Items();

        await RunAsync(host, id);

        // orologio fisso 2026-12-09 12:00 UTC -> prossimo 03:00 del giorno dopo
        Assert.Equal(new DateTime(2026, 12, 10, 3, 0, 0, DateTimeKind.Utc), (await host.GetSourceAsync(id)).NextRunAt);
    }

    [Fact]
    public async Task UnknownSourceId_Throws()
    {
        await using var host = await CreateAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(host, 9999));
    }

    // ---- storico ----

    [Fact]
    public async Task RunHistory_IsPurgedToTheLast50()
    {
        await using var host = await CreateAsync();
        var id = await host.AddSourceAsync();
        host.Connector.Script = (_, _) => ScriptedConnector.Items();

        for (var i = 0; i < DataSourceRunner.RunHistoryToKeep + 3; i++)
        {
            await RunAsync(host, id);
            host.Clock.Advance(TimeSpan.FromMinutes(1));
        }

        Assert.Equal(DataSourceRunner.RunHistoryToKeep, (await host.GetRunsAsync(id)).Count);
    }
}
