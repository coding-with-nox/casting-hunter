using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CastingRadar.Infrastructure.Persistence.Repositories;

/// <summary>Vista legacy bandi di DataSources (Kind=Bando, ConnectorType=legacy-bando).</summary>
public class BandoSourceRepository(CastingRadarDbContext db) : IBandoSourceRepository
{
    private IQueryable<DataSource> Bando =>
        db.DataSources.Where(s => s.Kind == DataSourceKind.Bando && s.ConnectorType == LegacyConnectorTypes.Bando);

    public async Task<IEnumerable<DataSource>> GetAllAsync(CancellationToken ct = default) =>
        await Bando
            .OrderBy(s => s.Priority)
            .ThenBy(s => s.Name)
            .ToListAsync(ct);

    public async Task<DataSource?> GetByIdAsync(int id, CancellationToken ct = default) =>
        await Bando.FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<DataSource?> GetByNameAsync(string name, CancellationToken ct = default) =>
        await Bando.FirstOrDefaultAsync(s => s.Name == name, ct);

    public async Task AddAsync(DataSource source, CancellationToken ct = default)
    {
        db.DataSources.Add(source);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(DataSource source, CancellationToken ct = default)
    {
        db.DataSources.Update(source);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(string name, CancellationToken ct = default)
    {
        var source = await Bando.FirstOrDefaultAsync(s => s.Name == name, ct);
        if (source is not null)
        {
            db.DataSources.Remove(source);
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task DeleteByIdAsync(int id, CancellationToken ct = default)
    {
        var source = await Bando.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (source is not null)
        {
            db.DataSources.Remove(source);
            await db.SaveChangesAsync(ct);
        }
    }
}
