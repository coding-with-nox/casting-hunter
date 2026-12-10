using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CastingRadar.Infrastructure.Persistence.Repositories;

public class DistributionSettingsRepository(CastingRadarDbContext db) : IDistributionSettingsRepository
{
    public Task<DistributionSettings?> GetAsync(CancellationToken ct = default) =>
        db.DistributionSettings.OrderBy(s => s.UpdatedAt).FirstOrDefaultAsync(ct);

    public async Task AddAsync(DistributionSettings settings, CancellationToken ct = default)
    {
        db.DistributionSettings.Add(settings);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
