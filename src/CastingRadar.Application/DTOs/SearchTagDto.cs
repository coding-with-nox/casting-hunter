using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.DTOs;

public record SearchTagDto(int Id, TagScope Scope, TagMode Mode, string Term, DateTime CreatedAt)
{
    public static SearchTagDto FromEntity(SearchTag t) => new(t.Id, t.Scope, t.Mode, t.Term, t.CreatedAt);
}

public record CreateSearchTagRequest(TagScope Scope, TagMode Mode, string? Term);
