using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CastingRadar.Infrastructure.Persistence.Repositories;

public class SearchTagRepository(CastingRadarDbContext db) : ISearchTagRepository
{
    public async Task<IReadOnlyList<SearchTag>> GetAllAsync(TagScope? scope = null, CancellationToken ct = default)
    {
        var q = db.SearchTags.AsNoTracking().AsQueryable();
        if (scope is not null) q = q.Where(t => t.Scope == scope);
        return await q.OrderBy(t => t.Scope).ThenBy(t => t.Mode).ThenBy(t => t.Term).ToListAsync(ct);
    }

    public Task<SearchTag?> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.SearchTags.FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<bool> ExistsAsync(TagScope scope, TagMode mode, string term, string? ownerId, CancellationToken ct = default) =>
        db.SearchTags.AnyAsync(t => t.Scope == scope && t.Mode == mode && t.Term == term && t.OwnerId == ownerId, ct);

    public async Task AddAsync(SearchTag tag, CancellationToken ct = default)
    {
        db.SearchTags.Add(tag);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        var tag = await db.SearchTags.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (tag is null) return false;
        db.SearchTags.Remove(tag);
        await db.SaveChangesAsync(ct);
        return true;
    }
}
