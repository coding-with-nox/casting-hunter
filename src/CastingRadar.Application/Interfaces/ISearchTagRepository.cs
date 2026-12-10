using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Interfaces;

public interface ISearchTagRepository
{
    Task<IReadOnlyList<SearchTag>> GetAllAsync(TagScope? scope = null, CancellationToken ct = default);
    Task<SearchTag?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<bool> ExistsAsync(TagScope scope, TagMode mode, string term, string? ownerId, CancellationToken ct = default);
    Task AddAsync(SearchTag tag, CancellationToken ct = default);
    Task<bool> DeleteAsync(int id, CancellationToken ct = default);
}
