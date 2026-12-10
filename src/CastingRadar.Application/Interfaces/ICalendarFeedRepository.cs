using CastingRadar.Domain.Entities;

namespace CastingRadar.Application.Interfaces;

public interface ICalendarFeedRepository
{
    /// <summary>Riga di configurazione del feed (tracciata) o null se mai creata.</summary>
    Task<CalendarFeedSetting?> GetAsync(CancellationToken ct = default);
    Task AddAsync(CalendarFeedSetting setting, CancellationToken ct = default);
    Task SaveAsync(CancellationToken ct = default);
}
