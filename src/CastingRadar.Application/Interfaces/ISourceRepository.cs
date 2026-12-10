using CastingRadar.Domain.Entities;

namespace CastingRadar.Application.Interfaces;

/// <summary>Vista legacy di DataSources filtrata per Kind=Casting e ConnectorType legacy.</summary>
public interface ISourceRepository
{
    Task<IEnumerable<DataSource>> GetAllAsync(CancellationToken ct = default);
    Task<DataSource?> GetByNameAsync(string name, CancellationToken ct = default);
    Task AddAsync(DataSource source, CancellationToken ct = default);
    Task UpsertAsync(DataSource source, CancellationToken ct = default);
    Task UpdateAsync(DataSource source, CancellationToken ct = default);
    Task DeleteAsync(string name, CancellationToken ct = default);
}
