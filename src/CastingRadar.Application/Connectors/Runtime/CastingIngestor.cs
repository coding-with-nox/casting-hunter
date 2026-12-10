using CastingRadar.Application.Interfaces;
using CastingRadar.Application.Tags;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Application.Connectors.Runtime;

/// <summary>Replica ScrapeAllSourcesHandler: dedup in-run e su DB per ContentHash, notifiche con tetto per run di fonte.</summary>
public sealed class CastingIngestor(
    ICastingRepository castings, INotificationService notifications, ILogger<CastingIngestor> logger,
    ISearchTagRepository? tags = null)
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

        // Notifiche solo per i casting che passano i tag di ricerca (scope Casting).
        var matcher = new SearchTagMatcher([]);
        if (tags is not null)
        {
            try
            {
                matcher = new SearchTagMatcher((await tags.GetAllAsync(TagScope.Casting, ct)).Select(t => new TagTerm(t.Mode, t.Term)));
            }
            catch (Exception ex) { logger.LogWarning(ex, "Tag di ricerca non leggibili: notifiche senza filtro"); }
        }

        var sent = 0;
        foreach (var call in fresh)
        {
            if (sent >= MaxNotifications) break;
            if (!matcher.Evaluate(call.Title, call.Description).Included) continue;
            try { await notifications.SendAsync(call, ct); sent++; }
            catch (Exception ex) { logger.LogWarning(ex, "Notifica fallita per casting {Id}", call.Id); }
        }
    }
}
