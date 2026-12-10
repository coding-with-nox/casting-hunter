using CastingRadar.Application.Crm;
using CastingRadar.Application.Interfaces;
using Microsoft.Extensions.Options;

namespace CastingRadar.Worker;

/// <summary>
/// Job CRM: regole di follow-up (attivita' suggerite) e sincronizzazione IMAP in sola lettura.
/// Non invia mai email. Una sync manuale richiesta dall'API (SyncRequestedAt) parte al giro successivo.
/// </summary>
public sealed class CrmJobsService(IServiceScopeFactory scopes, TimeProvider clock, ILogger<CrmJobsService> logger)
    : BackgroundService
{
    private DateTime? _lastFollowUpCheck;
    private DateTime _lastEmail = DateTime.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("CrmJobsService avviato");
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
            do
            {
                try { await RunOnceAsync(stoppingToken); }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Ciclo job CRM fallito");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>
    /// Follow-up settimanale: gira quando scatta il cron persistito (default lunedi' 08:00 Europe/Rome), una volta per
    /// occorrenza. Un riavvio del Worker non recupera le occorrenze perse mentre era fermo.
    /// </summary>
    internal async Task RunFollowUpIfDueAsync(IServiceProvider sp, DateTime now, CancellationToken ct)
    {
        var since = _lastFollowUpCheck ??= now;
        var cfg = (await sp.GetRequiredService<DistributionSettingsService>().GetAsync(ct)).FollowUp;
        if (!cfg.Enabled) { _lastFollowUpCheck = now; return; }
        if (!Cronos.CronExpression.TryParse(cfg.Cron, Cronos.CronFormat.Standard, out var cron))
        {
            logger.LogWarning("Cron del follow-up non valido: {Cron}", cfg.Cron);
            _lastFollowUpCheck = now;
            return;
        }
        var next = cron.GetNextOccurrence(DateTime.SpecifyKind(since, DateTimeKind.Utc), CrmTime.Resolve(cfg.TimeZone));
        if (next is null || next.Value > now) return;
        _lastFollowUpCheck = now;
        await sp.GetRequiredService<FollowUpEngine>().RunAsync(ct);
    }

    internal async Task RunOnceAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        using var scope = scopes.CreateScope();
        var opt = scope.ServiceProvider.GetRequiredService<IOptions<CrmOptions>>().Value;

        await RunFollowUpIfDueAsync(scope.ServiceProvider, now, ct);

        var settings = await scope.ServiceProvider.GetRequiredService<IEmailRepository>().GetSettingsAsync(ct);
        var requested = settings?.SyncRequestedAt is not null;
        var due = now - _lastEmail >= TimeSpan.FromMinutes(Math.Max(1, opt.Email.PollMinutes));
        if (settings is { Enabled: true } && (requested || (opt.Email.SyncEnabled && due)))
        {
            _lastEmail = now;
            var res = await scope.ServiceProvider.GetRequiredService<EmailSyncService>().SyncAsync(requested, ct);
            if (res.Imported > 0 || res.Error is not null)
                logger.LogInformation("Sync email: importati {Imported}, collegati {Linked}, errore {Error}",
                    res.Imported, res.Linked, res.Error ?? "-");
        }
    }
}
