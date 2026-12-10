using CastingRadar.Api.Auth;
using System.Text.Json;
using CastingRadar.Application.Connectors;
using CastingRadar.Application.DTOs;
using CastingRadar.Application.Interfaces;
using CastingRadar.Application.Scheduling;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Api.Endpoints;

/// <summary>
/// Livello connettori (design §5.2): lista/dettaglio/salute/storico run/richiesta run manuale/modifica delle
/// DataSource e cambi pagina. L'API non esegue mai i run: imposta ManualRunRequestedAt, li esegue il Worker.
/// Gli endpoint legacy per nome (/{name}/enabled, /{name}, scrape-all, ...) restano in SourceEndpoints.
/// </summary>
public static class DataSourceEndpoints
{
    public static IEndpointRouteBuilder MapDataSourceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sources").RequireWriterOnWrites();

        group.MapGet("/", async (
            string? kind, bool? enabled, string? status,
            IDataSourceRepository repo, IEnumerable<ICastingScraperStrategy> casting, IEnumerable<IBandoScraperStrategy> bandi,
            TimeProvider clock, CancellationToken ct) =>
        {
            DataSourceKind? kindFilter = null;
            if (!string.IsNullOrWhiteSpace(kind))
            {
                if (!Enum.TryParse<DataSourceKind>(kind, true, out var k))
                    return Results.BadRequest(new { message = "kind non valido. Valori: Casting, Bando, Lead, PageMonitor" });
                kindFilter = k;
            }
            SourceHealth? healthFilter = null;
            if (!string.IsNullOrWhiteSpace(status))
            {
                if (!Enum.TryParse<SourceHealth>(status, true, out var h))
                    return Results.BadRequest(new { message = "status non valido. Valori: Ok, Stale, Failing, Blocked, Disabled, NeverRun" });
                healthFilter = h;
            }

            var list = await repo.ListAsync(kindFilter, enabled, ct);
            var ctx = await LoadContextAsync(repo, casting, bandi, clock, ct);
            var dtos = list.Select(s => ctx.ToDto(s)).Where(d => healthFilter is null || d.Health == healthFilter).ToList();
            return Results.Ok(dtos);
        });

        group.MapGet("/health", async (
            IDataSourceRepository repo, IEnumerable<ICastingScraperStrategy> casting, IEnumerable<IBandoScraperStrategy> bandi,
            TimeProvider clock, CancellationToken ct) =>
        {
            var ctx = await LoadContextAsync(repo, casting, bandi, clock, ct);
            var list = await repo.ListAsync(null, null, ct);
            return Results.Ok(list.Select(s => new DataSourceHealthDto(
                s.Id, s.Name, s.Kind, DataSourceHealthEvaluator.Evaluate(s, ctx.Now), s.LastSuccessAt,
                s.ConsecutiveFailures, ctx.Pending.GetValueOrDefault(s.Id))));
        });

        group.MapGet("/{id:int}", async (
            int id, IDataSourceRepository repo, IEnumerable<ICastingScraperStrategy> casting, IEnumerable<IBandoScraperStrategy> bandi,
            TimeProvider clock, CancellationToken ct) =>
        {
            var s = await repo.GetByIdAsync(id, ct);
            if (s is null) return Results.NotFound(new { message = "Fonte non trovata" });
            var ctx = await LoadContextAsync(repo, casting, bandi, clock, ct);
            return Results.Ok(ctx.ToDto(s, details: true));
        });

        group.MapGet("/{id:int}/runs", async (
            int id, int? take, IDataSourceRepository repo, IDataSourceRunRepository runs, CancellationToken ct) =>
        {
            if (await repo.GetByIdAsync(id, ct) is null) return Results.NotFound(new { message = "Fonte non trovata" });
            var list = await runs.ListAsync(id, Math.Clamp(take ?? 20, 1, 50), ct);
            return Results.Ok(list.Select(DataSourceRunDto.FromEntity));
        });

        group.MapPost("/{id:int}/run", async (
            int id, IDataSourceRepository repo, ConnectorRegistry registry, SchedulerOptions scheduler,
            TimeProvider clock, CancellationToken ct) =>
        {
            var s = await repo.GetByIdAsync(id, ct);
            if (s is null) return Results.NotFound(new { message = "Fonte non trovata" });
            var now = clock.GetUtcNow().UtcDateTime;
            if (!s.IsEnabled) return Results.Conflict(new { message = "Fonte disattivata: riattivala prima di eseguirla" });
            if (s.RunningSince is { } since && since > now - TimeSpan.FromMinutes(scheduler.MaxRunMinutes))
                return Results.Conflict(new { message = "La fonte e' gia' in esecuzione" });
            if (!registry.TryGet(s.ConnectorType, out _))
                return Results.Conflict(new { message = "Connettore non disponibile: esecuzione manuale non possibile" });

            // Richiesta gia' in coda: idempotente, si mantiene la data originale.
            if (s.ManualRunRequestedAt is null)
            {
                s.RequestManualRun(now);
                await repo.UpdateAsync(s, ct);
            }
            return Results.Accepted($"/api/sources/{id}",
                new RunRequestedDto("Richiesta presa in carico: il Worker la eseguira' a breve", s.ManualRunRequestedAt!.Value));
        }).RequireRateLimiting("source-run");

        group.MapPut("/{id:int}", async (
            int id, UpdateDataSourceRequest req, IDataSourceRepository repo, ConnectorRegistry registry,
            SchedulerOptions scheduler, IEnumerable<ICastingScraperStrategy> casting, IEnumerable<IBandoScraperStrategy> bandi,
            TimeProvider clock, CancellationToken ct) =>
        {
            var s = await repo.GetByIdAsync(id, ct);
            if (s is null) return Results.NotFound(new { message = "Fonte non trovata" });

            var errors = new Dictionary<string, string>();

            if (req.BaseUrl is not null && !IsHttpUrl(req.BaseUrl))
                errors["baseUrl"] = "URL non valido (http/https assoluto)";

            var mode = req.ScheduleMode ?? s.ScheduleMode;
            var interval = req.IntervalMinutes ?? s.IntervalMinutes;
            var cron = req.CronExpression ?? s.CronExpression;
            var scheduleChanged = req.ScheduleMode is not null || req.IntervalMinutes is not null || req.CronExpression is not null;
            if (scheduleChanged)
            {
                if (mode == ScheduleMode.Interval)
                {
                    if (interval is null or <= 0) errors["intervalMinutes"] = "Obbligatorio con modalita' Interval";
                    else if (interval < scheduler.MinIntervalMinutes)
                        errors["intervalMinutes"] = $"Intervallo minimo: {scheduler.MinIntervalMinutes} minuti";
                }
                else if (mode == ScheduleMode.Cron && !NextRunCalculator.IsValidCron(cron))
                    errors["cronExpression"] = "Espressione cron non valida (5 campi, UTC)";
            }

            if (req.OptionsJson is not null)
            {
                try
                {
                    if (req.OptionsJson.Length > 0) JsonDocument.Parse(req.OptionsJson).Dispose();
                    if (registry.TryGet(s.ConnectorType, out var connector))
                        connector.ValidateOptions(req.OptionsJson.Length == 0 ? null : req.OptionsJson);
                }
                catch (JsonException) { errors["optionsJson"] = "JSON non valido"; }
                catch (ConnectorException ex) { errors["optionsJson"] = ex.Message; }
            }

            var robots = req.RobotsPolicy ?? s.RobotsPolicy;
            var robotsReason = req.RobotsExceptionReason ?? s.RobotsExceptionReason;
            var ua = req.UserAgentPolicy ?? s.UserAgentPolicy;
            var uaReason = req.UserAgentExceptionReason ?? s.UserAgentExceptionReason;
            if (robots == RobotsPolicy.Ignore && string.IsNullOrWhiteSpace(robotsReason))
                errors["robotsExceptionReason"] = "Motivo obbligatorio per robots.txt ignorato";
            if (ua == UserAgentPolicy.Browser && string.IsNullOrWhiteSpace(uaReason))
                errors["userAgentExceptionReason"] = "Motivo obbligatorio per User-Agent da browser";

            if (errors.Count > 0)
                return Results.UnprocessableEntity(new { message = "Dati non validi", errors });

            if (req.IsEnabled is { } en) s.SetEnabled(en);
            if (req.BaseUrl is not null) s.SetBaseUrl(req.BaseUrl);
            if (req.OptionsJson is not null) s.SetOptionsJson(req.OptionsJson.Length == 0 ? null : req.OptionsJson);
            if (req.RobotsPolicy is not null || req.UserAgentPolicy is not null
                || req.RobotsExceptionReason is not null || req.UserAgentExceptionReason is not null)
                s.SetPolicies(robots, robotsReason, ua, uaReason);
            if (scheduleChanged)
            {
                s.SetSchedule(mode, interval, cron);
                s.SetNextRunAt(NextRunCalculator.Reschedule(s, clock.GetUtcNow().UtcDateTime));
            }
            await repo.UpdateAsync(s, ct);

            var ctx = await LoadContextAsync(repo, casting, bandi, clock, ct);
            return Results.Ok(ctx.ToDto(s, details: true));
        });

        // ---- cambi pagina (PageMonitor) ----
        // Registrati prima dei percorsi con {id} non e' necessario: i vincoli :int e i letterali hanno la precedenza.

        group.MapGet("/page-changes", async (
            bool? reviewed, int? take, IPageChangeEventRepository events, CancellationToken ct) =>
        {
            var list = await events.ListAsync(null, reviewed, take ?? 100, ct);
            return Results.Ok(list.Select(v => PageChangeEventDto.FromEntity(v.Event, v.SourceName)));
        });

        group.MapGet("/{id:int}/page-changes", async (
            int id, bool? reviewed, int? take, IDataSourceRepository repo, IPageChangeEventRepository events, CancellationToken ct) =>
        {
            if (await repo.GetByIdAsync(id, ct) is null) return Results.NotFound(new { message = "Fonte non trovata" });
            var list = await events.ListAsync(id, reviewed, take ?? 100, ct);
            return Results.Ok(list.Select(v => PageChangeEventDto.FromEntity(v.Event, v.SourceName)));
        });

        group.MapPut("/page-changes/{id:int}", async (
            int id, ReviewPageChangeRequest req, IPageChangeEventRepository events, TimeProvider clock, CancellationToken ct) =>
        {
            var e = await events.GetByIdAsync(id, ct);
            if (e is null) return Results.NotFound(new { message = "Evento non trovato" });
            e.SetReviewed(req.Reviewed, clock.GetUtcNow().UtcDateTime);
            await events.UpdateAsync(e, ct);
            var name = await events.GetSourceNameAsync(e.DataSourceId, ct) ?? string.Empty;
            return Results.Ok(PageChangeEventDto.FromEntity(e, name));
        });

        // Gli endpoint /api/calls-ricorrenti sono di WP10 (CallRicorrentiEndpoints.cs): vedi Program.cs.

        return app;
    }

    private static bool IsHttpUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps);

    private sealed record Ctx(
        DateTime Now, IReadOnlyDictionary<int, int> Pending, IReadOnlyDictionary<int, int> CallIds,
        HashSet<string> CastingNames, HashSet<string> BandoNames)
    {
        public DataSourceDto ToDto(DataSource s, bool details = false) => DataSourceDto.FromEntity(
            s, DataSourceHealthEvaluator.Evaluate(s, Now),
            hasCustomScraper: s.Kind switch
            {
                DataSourceKind.Casting => CastingNames.Contains(s.Name),
                DataSourceKind.Bando => BandoNames.Contains(s.Name),
                _ => false,
            },
            pendingPageChanges: Pending.GetValueOrDefault(s.Id),
            callRicorrenteId: CallIds.TryGetValue(s.Id, out var cid) ? cid : null,
            includeDetails: details);
    }

    private static async Task<Ctx> LoadContextAsync(
        IDataSourceRepository repo, IEnumerable<ICastingScraperStrategy> casting, IEnumerable<IBandoScraperStrategy> bandi,
        TimeProvider clock, CancellationToken ct) =>
        new(clock.GetUtcNow().UtcDateTime,
            await repo.CountPendingPageChangesAsync(ct),
            await repo.GetCallRicorrenteIdsAsync(ct),
            casting.Select(c => c.SourceName).ToHashSet(StringComparer.OrdinalIgnoreCase),
            bandi.Select(b => b.SourceName).ToHashSet(StringComparer.OrdinalIgnoreCase));
}
