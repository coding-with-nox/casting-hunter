using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CastingRadar.Infrastructure.Persistence.Repositories;

public class DataSourceRepository(CastingRadarDbContext db) : IDataSourceRepository
{
    public async Task<IReadOnlyList<DataSource>> ListAsync(DataSourceKind? kind = null, bool? enabled = null, CancellationToken ct = default)
    {
        var q = db.DataSources.AsQueryable();
        if (kind is { } k) q = q.Where(s => s.Kind == k);
        if (enabled is { } e) q = q.Where(s => s.IsEnabled == e);
        return await q.OrderBy(s => s.Priority).ThenBy(s => s.Name).ToListAsync(ct);
    }

    public Task<DataSource?> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.DataSources.FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<DataSource?> GetByNameAsync(DataSourceKind kind, string name, CancellationToken ct = default) =>
        db.DataSources.FirstOrDefaultAsync(s => s.Kind == kind && s.Name == name, ct);

    public Task<bool> ExistsAsync(DataSourceKind kind, string name, CancellationToken ct = default) =>
        db.DataSources.AnyAsync(s => s.Kind == kind && s.Name == name, ct);

    public async Task AddAsync(DataSource source, CancellationToken ct = default)
    {
        db.DataSources.Add(source);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> TryAddAsync(DataSource source, CancellationToken ct = default)
    {
        if (await ExistsAsync(source.Kind, source.Name, ct)) return false;
        db.DataSources.Add(source);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            // Inserita da un altro processo tra controllo e insert (indice unico): ignorare.
            db.Entry(source).State = EntityState.Detached;
            return false;
        }
    }

    public async Task UpdateAsync(DataSource source, CancellationToken ct = default)
    {
        if (db.Entry(source).State == EntityState.Detached) db.DataSources.Update(source);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default) =>
        await db.DataSources.Where(s => s.Id == id).ExecuteDeleteAsync(ct);

    public async Task<IReadOnlyList<DataSource>> GetDueAsync(DateTime now, TimeSpan leaseTimeout, CancellationToken ct = default)
    {
        var leaseLimit = now - leaseTimeout;
        return await db.DataSources
            .Where(s => s.IsEnabled
                && (s.RunningSince == null || s.RunningSince < leaseLimit)
                && (s.ManualRunRequestedAt != null
                    || (s.ScheduleMode != ScheduleMode.Manual && s.NextRunAt != null && s.NextRunAt <= now)))
            .OrderBy(s => s.Priority).ThenBy(s => s.Id)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<DataSource>> GetUnscheduledAsync(CancellationToken ct = default) =>
        await db.DataSources
            .Where(s => s.IsEnabled && s.ScheduleMode != ScheduleMode.Manual && s.NextRunAt == null)
            .ToListAsync(ct);

    public async Task<bool> TryAcquireLeaseAsync(int id, string owner, DateTime now, TimeSpan leaseTimeout, CancellationToken ct = default)
    {
        var limit = now - leaseTimeout;
        var rows = await db.DataSources
            .Where(s => s.Id == id && (s.RunningSince == null || s.RunningSince < limit))
            .ExecuteUpdateAsync(u => u
                .SetProperty(s => s.RunningSince, now)
                .SetProperty(s => s.RunningBy, owner), ct);
        return rows == 1;
    }

    public async Task ReleaseLeaseAsync(int id, CancellationToken ct = default) =>
        await db.DataSources.Where(s => s.Id == id)
            .ExecuteUpdateAsync(u => u
                .SetProperty(s => s.RunningSince, (DateTime?)null)
                .SetProperty(s => s.RunningBy, (string?)null), ct);

    public async Task<IReadOnlyDictionary<int, int>> CountPendingPageChangesAsync(CancellationToken ct = default) =>
        await db.PageChangeEvents.Where(e => e.ReviewedAt == null)
            .GroupBy(e => e.DataSourceId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

    public async Task<IReadOnlyDictionary<int, int>> GetCallRicorrenteIdsAsync(CancellationToken ct = default) =>
        await db.CallRicorrenti.Where(c => c.DataSourceId != null)
            .GroupBy(c => c.DataSourceId!.Value)
            .Select(g => new { g.Key, Id = g.Min(c => c.Id) })
            .ToDictionaryAsync(x => x.Key, x => x.Id, ct);
}

public class DataSourceRunRepository(CastingRadarDbContext db) : IDataSourceRunRepository
{
    public async Task AddAsync(DataSourceRun run, CancellationToken ct = default)
    {
        db.DataSourceRuns.Add(run);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(DataSourceRun run, CancellationToken ct = default)
    {
        if (db.Entry(run).State == EntityState.Detached) db.DataSourceRuns.Update(run);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<DataSourceRun>> ListAsync(int dataSourceId, int take = 20, CancellationToken ct = default) =>
        await db.DataSourceRuns.AsNoTracking()
            .Where(r => r.DataSourceId == dataSourceId)
            .OrderByDescending(r => r.StartedAt).ThenByDescending(r => r.Id)
            .Take(Math.Clamp(take, 1, 50))
            .ToListAsync(ct);

    public async Task PurgeAsync(int dataSourceId, int keep = 50, CancellationToken ct = default)
    {
        var keepIds = db.DataSourceRuns.Where(r => r.DataSourceId == dataSourceId)
            .OrderByDescending(r => r.StartedAt).ThenByDescending(r => r.Id)
            .Take(keep).Select(r => r.Id);
        await db.DataSourceRuns.Where(r => r.DataSourceId == dataSourceId && !keepIds.Contains(r.Id))
            .ExecuteDeleteAsync(ct);
    }
}

public class PageChangeEventRepository(CastingRadarDbContext db) : IPageChangeEventRepository
{
    public async Task AddAsync(PageChangeEvent evt, CancellationToken ct = default)
    {
        db.PageChangeEvents.Add(evt);
        await db.SaveChangesAsync(ct);
    }

    public Task<PageChangeEvent?> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.PageChangeEvents.FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task UpdateAsync(PageChangeEvent evt, CancellationToken ct = default)
    {
        if (db.Entry(evt).State == EntityState.Detached) db.PageChangeEvents.Update(evt);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<PageChangeEventView>> ListAsync(int? dataSourceId = null, bool? reviewed = null, int take = 100, CancellationToken ct = default)
    {
        var q = db.PageChangeEvents.AsNoTracking().AsQueryable();
        if (dataSourceId is { } id) q = q.Where(e => e.DataSourceId == id);
        if (reviewed is { } r) q = r ? q.Where(e => e.ReviewedAt != null) : q.Where(e => e.ReviewedAt == null);
        var rows = await (from e in q
                          join s in db.DataSources on e.DataSourceId equals s.Id
                          orderby e.DetectedAt descending, e.Id descending
                          select new { Event = e, s.Name })
            .Take(Math.Clamp(take, 1, 500)).ToListAsync(ct);
        return rows.Select(x => new PageChangeEventView(x.Event, x.Name)).ToList();
    }

    public Task<string?> GetSourceNameAsync(int dataSourceId, CancellationToken ct = default) =>
        db.DataSources.Where(s => s.Id == dataSourceId).Select(s => s.Name).FirstOrDefaultAsync(ct);
}
