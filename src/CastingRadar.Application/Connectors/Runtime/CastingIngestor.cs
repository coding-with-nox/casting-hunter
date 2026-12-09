using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Application.Connectors.Runtime;

/// <summary>Replica ScrapeAllSourcesHandler: dedup in-run e su DB per ContentHash, notifiche con tetto per run di fonte.</summary>
public sealed class CastingIngestor(
    ICastingRepository castings, INotificationService notifications, ILogger<CastingIngestor> logger)
{
    public const int MaxNotifications = 10;

    private readonly List<CastingCall> _candidates = [];

    public int Found => _candidates.Count;
    public int New { get; private set; }
    public int Skipped { get; private set; }

    public void Begin() { _candidates.Clear(); New = Skipped = 0; }

    public void Add(CastingCandidate c) => _candidates.Add(c.Call);

    public async Task FlushAsync(CancellationToken ct)
    {
        var seen = new HashSet<string>();
        var fresh = new List<CastingCall>();
        foreach (var call in _candidates)
        {
            if (seen.Add(call.ContentHash) && !await castings.ExistsByHashAsync(call.ContentHash, ct))
                fresh.Add(call);
            else
                Skipped++;
        }
        _candidates.Clear();

        if (fresh.Count == 0) return;
        await castings.AddRangeAsync(fresh, ct);
        New = fresh.Count;

        var sent = 0;
        foreach (var call in fresh)
        {
            if (sent >= MaxNotifications) break;
            try { await notifications.SendAsync(call, ct); sent++; }
            catch (Exception ex) { logger.LogWarning(ex, "Notifica fallita per casting {Id}", call.Id); }
        }
    }
}
