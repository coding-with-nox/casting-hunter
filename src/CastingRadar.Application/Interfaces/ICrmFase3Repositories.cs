using CastingRadar.Domain.Entities;

namespace CastingRadar.Application.Interfaces;

public interface IDistributionSettingsRepository
{
    /// <summary>Riga di impostazioni (tracciata) o null se mai salvata.</summary>
    Task<DistributionSettings?> GetAsync(CancellationToken ct = default);
    Task AddAsync(DistributionSettings settings, CancellationToken ct = default);
    Task SaveAsync(CancellationToken ct = default);
}
