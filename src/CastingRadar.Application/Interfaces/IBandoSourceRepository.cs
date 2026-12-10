using CastingRadar.Domain.Entities;

namespace CastingRadar.Application.Interfaces;

/// <summary>Vista legacy di DataSources filtrata per Kind=Bando e ConnectorType legacy.</summary>
public interface IBandoSourceRepository
{
    Task<IEnumerable<DataSource>> GetAllAsync(CancellationToken ct = default);
    Task<DataSource?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<DataSource?> GetByNameAsync(string name, CancellationToken ct = default);
    Task AddAsync(DataSource source, CancellationToken ct = default);
    Task UpdateAsync(DataSource source, CancellationToken ct = default);
    Task DeleteAsync(string name, CancellationToken ct = default);
    Task DeleteByIdAsync(int id, CancellationToken ct = default);
}
