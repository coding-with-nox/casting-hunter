using CastingRadar.Domain.Entities;
using CastingRadar.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CastingRadar.Infrastructure.Connectors.PageMonitor;

/// <summary>Accesso al registro delle call ricorrenti (WP10; vive qui per non toccare i file condivisi).</summary>
public interface ICallRicorrenteRepository
{
    Task<IReadOnlyList<CallRicorrente>> ListAsync(CancellationToken ct = default);
    Task<CallRicorrente?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<CallRicorrente?> GetByNameAsync(string name, CancellationToken ct = default);
    /// <summary>Inserisce se manca il nome; conflitto sull'indice unico (altro processo) ignorato. true = inserita.</summary>
    Task<bool> TryAddAsync(CallRicorrente call, CancellationToken ct = default);
    Task UpdateAsync(CallRicorrente call, CancellationToken ct = default);
    /// <summary>DataSourceId che hanno almeno un PageChangeEvent non rivisto.</summary>
    Task<IReadOnlySet<int>> GetDataSourceIdsWithUnreviewedChangesAsync(CancellationToken ct = default);
}

public sealed class CallRicorrenteRepository(CastingRadarDbContext db) : ICallRicorrenteRepository
{
    public async Task<IReadOnlyList<CallRicorrente>> ListAsync(CancellationToken ct = default) =>
        await db.CallRicorrenti.AsNoTracking().OrderBy(c => c.Id).ToListAsync(ct);

    public Task<CallRicorrente?> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.CallRicorrenti.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<CallRicorrente?> GetByNameAsync(string name, CancellationToken ct = default) =>
        db.CallRicorrenti.FirstOrDefaultAsync(c => c.Name == name, ct);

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

    public async Task<IReadOnlySet<int>> GetDataSourceIdsWithUnreviewedChangesAsync(CancellationToken ct = default) =>
        (await db.PageChangeEvents.Where(e => e.ReviewedAt == null).Select(e => e.DataSourceId).Distinct().ToListAsync(ct))
        .ToHashSet();
}
