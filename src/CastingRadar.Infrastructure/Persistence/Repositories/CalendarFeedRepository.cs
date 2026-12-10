using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CastingRadar.Infrastructure.Persistence.Repositories;

public class CalendarFeedRepository(CastingRadarDbContext db) : ICalendarFeedRepository
{
    public Task<CalendarFeedSetting?> GetAsync(CancellationToken ct = default) =>
        db.CalendarFeedSettings.OrderBy(s => s.UpdatedAt).FirstOrDefaultAsync(ct);

    public async Task AddAsync(CalendarFeedSetting setting, CancellationToken ct = default)
    {
        db.CalendarFeedSettings.Add(setting);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
