using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.DTOs;

public record SourceStatusDto(
    string Name,
    SourceRegion Region,
    string? Url,
    bool IsEnabled,
    DateTime? LastScrapedAt,
    int ErrorCount,
    bool HasCustomScraper)
{
    public static SourceStatusDto FromEntity(DataSource s, bool hasCustomScraper = false) =>
        new(s.Name, s.Region, s.BaseUrl, s.IsEnabled, s.LastSuccessAt, s.ConsecutiveFailures, hasCustomScraper);

    public static SourceStatusDto FromScraper(string name, SourceRegion region) =>
        new(name, region, null, true, null, 0, true);
}
