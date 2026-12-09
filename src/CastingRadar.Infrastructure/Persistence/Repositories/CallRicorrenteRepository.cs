using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CastingRadar.Infrastructure.Persistence.Repositories;

public class CallRicorrenteRepository(CastingRadarDbContext db) : ICallRicorrenteRepository
{
    public async Task<IReadOnlyList<CallRicorrente>> ListAsync(CancellationToken ct = default) =>
        await db.CallRicorrenti.OrderBy(c => c.Name).ToListAsync(ct);

    public Task<CallRicorrente?> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.CallRicorrenti.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<CallRicorrente?> GetByNameAsync(string name, CancellationToken ct = default) =>
        db.CallRicorrenti.FirstOrDefaultAsync(c => c.Name == name, ct);

    public Task<CallRicorrente?> GetByDataSourceIdAsync(int dataSourceId, CancellationToken ct = default) =>
        db.CallRicorrenti.Where(c => c.DataSourceId == dataSourceId).OrderBy(c => c.Id).FirstOrDefaultAsync(ct);

    public async Task AddAsync(CallRicorrente call, CancellationToken ct = default)
    {
        db.CallRicorrenti.Add(call);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> TryAddAsync(CallRicorrente call, CancellationToken ct = default)
    {
        if (await db.CallRicorrenti.AnyAsync(c => c.Name == call.Name, ct)) return false;
        db.CallRicorrenti.Add(call);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            db.Entry(call).State = EntityState.Detached;
            return false;
        }
    }

    public async Task UpdateAsync(CallRicorrente call, CancellationToken ct = default)
    {
        if (db.Entry(call).State == EntityState.Detached) db.CallRicorrenti.Update(call);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlySet<int>> GetIdsWithUnreviewedChangeAsync(CancellationToken ct = default)
    {
        var ids = await (from c in db.CallRicorrenti
                         where c.DataSourceId != null
                               && db.PageChangeEvents.Any(e => e.DataSourceId == c.DataSourceId && e.ReviewedAt == null)
                         select c.Id).ToListAsync(ct);
        return ids.ToHashSet();
    }

    public async Task<IReadOnlySet<int>> GetDataSourceIdsWithUnreviewedChangesAsync(CancellationToken ct = default) =>
        (await db.PageChangeEvents.Where(e => e.ReviewedAt == null).Select(e => e.DataSourceId).Distinct().ToListAsync(ct))
        .ToHashSet();
}
