using CastingRadar.Domain.Entities;

namespace CastingRadar.Application.Interfaces;

public interface IBandoRepository
{
    Task<IEnumerable<Bando>> GetAllAsync(CancellationToken ct = default);
    Task<Bando?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<bool> ExistsByHashAsync(string contentHash, CancellationToken ct = default);
    /// <summary>Seconda chiave di dedup (DataSourceId, ExternalId) dei bandi da connettore.</summary>
    Task<bool> ExistsByExternalIdAsync(int dataSourceId, string externalId, CancellationToken ct = default);
    Task AddAsync(Bando bando, CancellationToken ct = default);
    Task UpdateAsync(Bando bando, CancellationToken ct = default);
}
