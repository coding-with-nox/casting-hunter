using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CastingRadar.Infrastructure.Persistence.Repositories;

/// <summary>Vista legacy casting di DataSources (Kind=Casting, ConnectorType=legacy-casting).</summary>
public class SourceRepository(CastingRadarDbContext db) : ISourceRepository
{
    private IQueryable<DataSource> Casting =>
        db.DataSources.Where(s => s.Kind == DataSourceKind.Casting && s.ConnectorType == LegacyConnectorTypes.Casting);

    public async Task<IEnumerable<DataSource>> GetAllAsync(CancellationToken ct = default) =>
        await Casting.ToListAsync(ct);

    public async Task<DataSource?> GetByNameAsync(string name, CancellationToken ct = default) =>
        await Casting.FirstOrDefaultAsync(s => s.Name == name, ct);

    public async Task AddAsync(DataSource source, CancellationToken ct = default)
    {
        db.DataSources.Add(source);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(string name, CancellationToken ct = default)
    {
        var source = await Casting.FirstOrDefaultAsync(s => s.Name == name, ct);
        if (source is not null)
        {
            db.DataSources.Remove(source);
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task UpdateAsync(DataSource source, CancellationToken ct = default)
    {
        db.DataSources.Update(source);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpsertAsync(DataSource source, CancellationToken ct = default)
    {
        var existing = await Casting.AsNoTracking().AnyAsync(s => s.Name == source.Name, ct);
        if (!existing)
            db.DataSources.Add(source);
        else
            db.DataSources.Update(source);
        await db.SaveChangesAsync(ct);
    }
}
