using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CastingRadar.Infrastructure.Persistence.Repositories;

/// <summary>
/// Adattatore di compatibilità: le esclusioni parole dei bandi sono ora tag Scope=Bandi, Mode=Exclude
/// (tabella SearchTags). La tabella legacy BandoKeywordExclusions non viene più letta né scritta.
/// </summary>
public class BandoKeywordExclusionRepository(CastingRadarDbContext db) : IBandoKeywordExclusionRepository
{
    public async Task<IEnumerable<BandoKeywordExclusion>> GetAllAsync(CancellationToken ct = default)
    {
        var terms = await db.SearchTags.AsNoTracking()
            .Where(t => t.Scope == TagScope.Bandi && t.Mode == TagMode.Exclude)
            .OrderBy(t => t.Term).Select(t => t.Term).ToListAsync(ct);
        return terms.Select(BandoKeywordExclusion.Create).ToList();
    }

    public async Task<bool> ExistsByWordAsync(string word, CancellationToken ct = default)
    {
        var w = word.Trim().ToLowerInvariant();
        return await db.SearchTags.AnyAsync(t => t.Scope == TagScope.Bandi && t.Mode == TagMode.Exclude && t.Term == w, ct);
    }

    public async Task AddAsync(BandoKeywordExclusion exclusion, CancellationToken ct = default)
    {
        db.SearchTags.Add(SearchTag.Create(TagScope.Bandi, TagMode.Exclude, exclusion.Word));
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(string word, CancellationToken ct = default)
    {
        var w = word.Trim().ToLowerInvariant();
        var rows = await db.SearchTags.Where(t => t.Scope == TagScope.Bandi && t.Mode == TagMode.Exclude && t.Term == w).ToListAsync(ct);
        if (rows.Count == 0) return;
        db.SearchTags.RemoveRange(rows);
        await db.SaveChangesAsync(ct);
    }
}
