using CastingRadar.Application.DTOs;
using CastingRadar.Application.Interfaces;
using CastingRadar.Application.Tags;
using CastingRadar.Domain.Enums;
using CastingRadar.Domain.ValueObjects;

namespace CastingRadar.Application.UseCases.GetCastingCalls;

public class GetCastingCallsHandler(ICastingRepository repository, ISearchTagRepository tagRepository)
{
    public async Task<IEnumerable<CastingCallDto>> HandleAsync(ScraperFilter? filter = null, CancellationToken ct = default) =>
        (await HandleAsync(filter, showExcluded: false, ct)).Items;

    /// <summary>Applica i tag di ricerca (scope Casting). ExcludedCount e' indipendente da showExcluded.</summary>
    public async Task<TagFilteredResult<CastingCallDto>> HandleAsync(ScraperFilter? filter, bool showExcluded, CancellationToken ct = default)
    {
        var calls = await repository.GetAllAsync(filter, ct);
        var matcher = new SearchTagMatcher(
            (await tagRepository.GetAllAsync(TagScope.Casting, ct)).Select(t => new TagTerm(t.Mode, t.Term)));

        var items = new List<CastingCallDto>();
        var excluded = 0;
        foreach (var c in calls)
        {
            var r = matcher.Evaluate(c.Title, c.Description);
            if (!r.Included) excluded++;
            if (r.Included || showExcluded)
                items.Add(CastingCallDto.FromEntity(c) with { ExcludedReason = r.ExcludedReason, MatchedTags = r.MatchedTags });
        }
        return new TagFilteredResult<CastingCallDto>(items, excluded);
    }
}

public record TagFilteredResult<T>(IReadOnlyList<T> Items, int ExcludedCount);
