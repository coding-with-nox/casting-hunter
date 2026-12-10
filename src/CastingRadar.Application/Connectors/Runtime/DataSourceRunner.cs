using System.Diagnostics;
using CastingRadar.Application.Interfaces;
using CastingRadar.Application.Scheduling;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Application.Connectors.Runtime;

public sealed record DataSourceRunResult(
    RunStatus Status, int Found, int Eligible, int New, int Merged, int Skipped, string? Error, int DurationMs);

/// <summary>
/// Esegue un run di una fonte: lease, connettore, ingestione per tipo di item, checkpoint, storico e prossimo run.
/// Scoped (un run per scope). Errori attesi dei connettori diventano stato del run, mai eccezioni.
/// </summary>
public sealed class DataSourceRunner(
    IDataSourceRepository sources,
    IDataSourceRunRepository runs,
    ConnectorRegistry registry,
    IPoliteFetcherFactory fetchers,
    BandoIngestor bandoIngestor,
    LeadBatcher leadBatcher,
    PageChangeStore pageChanges,
    CastingIngestor castingIngestor,
    SchedulerOptions options,
    TimeProvider clock,
    ILogger<DataSourceRunner> logger)
{
    public const int RunHistoryToKeep = 50;

    public async Task<DataSourceRunResult> RunAsync(int dataSourceId, RunTrigger trigger, CancellationToken ct = default)
    {
        var source = await sources.GetByIdAsync(dataSourceId, ct)
            ?? throw new InvalidOperationException($"DataSource {dataSourceId} non trovata");

        var now = clock.GetUtcNow().UtcDateTime;
        var owner = $"{Environment.MachineName}:{Environment.ProcessId}";
        var leaseTimeout = TimeSpan.FromMinutes(options.MaxRunMinutes);

        // 1. lease anti-sovrapposizione
        if (!await sources.TryAcquireLeaseAsync(source.Id, owner, now, leaseTimeout, ct))
        {
            var skipped = DataSourceRun.Start(source.Id, trigger, now);
            skipped.Finish(RunStatus.Skipped, now, 0, 0, 0, 0, 0, "Gia' in esecuzione");
            await runs.AddAsync(skipped, ct);
            return new DataSourceRunResult(RunStatus.Skipped, 0, 0, 0, 0, 0, "Gia' in esecuzione", 0);
        }

        var run = DataSourceRun.Start(source.Id, trigger, now);
        DataSourceRunResult result;
        string? newState = null;
        try
        {
            // la richiesta manuale e' consumata appena il run parte
            source.ClearManualRunRequest();
            await sources.UpdateAsync(source, ct);
            await runs.AddAsync(run, ct);

            var sw = Stopwatch.StartNew();
            (result, newState) = await ExecuteAsync(source, trigger, now, sw, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // il run non resta in Running: chiuso come Error "Annullato" (RunStatus non ha uno stato Cancelled)
            try
            {
                run.Finish(RunStatus.Error, clock.GetUtcNow().UtcDateTime, 0, 0, 0, 0, 0, "Annullato");
                await runs.UpdateAsync(run, CancellationToken.None);
            }
            catch (Exception ex) { logger.LogWarning(ex, "Chiusura del run annullato di {Source} non riuscita", source.Name); }
            await sources.ReleaseLeaseAsync(source.Id, CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Run di {Source} fallito in modo imprevisto", source.Name);
            result = new DataSourceRunResult(RunStatus.Error, 0, 0, 0, 0, 0, Truncate(ex.Message), 0);
        }

        // chiusura: stato fonte, storico, prossimo run, lease
        var end = clock.GetUtcNow().UtcDateTime;
        try
        {
            source.RecordRunResult(result.Status, trigger, result.Found, result.Eligible, result.New,
                result.DurationMs, result.Error, end);
            if (newState is not null) source.SetState(newState);
            source.SetNextRunAt(NextRunCalculator.AfterRun(source, result.Status, source.ConsecutiveFailures, end, options.MaxBackoffDays));
            await sources.UpdateAsync(source, CancellationToken.None);

            run.Finish(result.Status, end, result.Found, result.Eligible, result.New, result.Merged, result.Skipped, result.Error);
            await runs.UpdateAsync(run, CancellationToken.None);
            await runs.PurgeAsync(source.Id, RunHistoryToKeep, CancellationToken.None);
        }
        finally
        {
            await sources.ReleaseLeaseAsync(source.Id, CancellationToken.None);
        }
        return result;
    }

    private async Task<(DataSourceRunResult, string?)> ExecuteAsync(
        DataSource source, RunTrigger trigger, DateTime startedAt, Stopwatch sw, CancellationToken ct)
    {
        IDataSourceConnector connector;
        try
        {
            connector = registry.Get(source.ConnectorType);
            connector.ValidateOptions(source.OptionsJson);
        }
        catch (ConnectorException ex)
        {
            return (Result(RunStatus.Error, ex.Message, sw), null);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(options.MaxRunMinutes));

        var ctx = new ConnectorContext(
            DataSourceInfo.FromEntity(source), fetchers.Create(source), clock,
            source.LastSuccessAt, source.StateJson, trigger, logger);

        // Policy ambiente per gli scraper legacy che usano il client nominato "Scraper".
        using var _ = ConnectorRunContext.Use(new ConnectorRunPolicy(
            source.Name, source.RobotsPolicy, source.UserAgentPolicy, source.MinDelayMs));

        try
        {
            await bandoIngestor.BeginAsync(source, startedAt, timeout.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return (Result(RunStatus.Error, "Timeout", sw), null);
        }
        leadBatcher.Begin(source);
        castingIngestor.Begin();

        int found = 0, eligibleOther = 0, newOther = 0, skippedOther = 0, mergedOther = 0;
        string? checkpoint = null;
        string? error = null;
        var status = RunStatus.Success;

        try
        {
            await foreach (var item in connector.FetchAsync(ctx, timeout.Token).WithCancellation(timeout.Token))
            {
                switch (item)
                {
                    case BandoCandidate b:
                        found++;
                        await bandoIngestor.IngestAsync(b, timeout.Token);
                        break;
                    case LeadCandidate l:
                        found++;
                        leadBatcher.Add(l);
                        break;
                    case PageChange p:
                        found++;
                        if (await pageChanges.StoreAsync(source, p, clock.GetUtcNow().UtcDateTime, timeout.Token)) newOther++;
                        else skippedOther++;
                        break;
                    case CastingCandidate c:
                        castingIngestor.Add(c);
                        break;
                    case ConnectorCheckpoint cp:
                        checkpoint = cp.StateJson;
                        break;
                }
            }
        }
        catch (ConnectorException ex)
        {
            error = ex.Message;
            status = ex.Kind == ConnectorFailureKind.Blocked ? RunStatus.Blocked
                : found > 0 || castingIngestor.Found > 0 ? RunStatus.Partial : RunStatus.Error;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            error = "Timeout";
            status = found > 0 || castingIngestor.Found > 0 ? RunStatus.Partial : RunStatus.Error;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Connettore {Type} fallito su {Source}", source.ConnectorType, source.Name);
            error = Truncate(ex.Message);
            status = found > 0 || castingIngestor.Found > 0 ? RunStatus.Partial : RunStatus.Error;
        }

        // Quanto gia' emesso viene comunque persistito (Partial).
        var castingFound = castingIngestor.Found;
        try
        {
            await leadBatcher.FlushAsync(clock.GetUtcNow().UtcDateTime, ct);
            await castingIngestor.FlushAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Persistenza finale fallita su {Source}", source.Name);
            error ??= Truncate(ex.Message);
            status = RunStatus.Partial;
        }

        var totalFound = found + castingFound;
        var eligible = bandoIngestor.Eligible + leadBatcher.Accepted + eligibleOther;
        var neu = bandoIngestor.New + leadBatcher.Created + castingIngestor.New + newOther;
        var merged = leadBatcher.Merged + mergedOther;
        var skipped = bandoIngestor.Skipped + leadBatcher.Skipped + castingIngestor.Skipped + skippedOther;

        return (new DataSourceRunResult(status, totalFound, eligible, neu, merged, skipped, error, (int)sw.ElapsedMilliseconds), checkpoint);
    }

    private static DataSourceRunResult Result(RunStatus status, string? error, Stopwatch sw) =>
        new(status, 0, 0, 0, 0, 0, error, (int)sw.ElapsedMilliseconds);

    private static string Truncate(string s) => s.Length > DataSource.MaxErrorLength ? s[..DataSource.MaxErrorLength] : s;
}
