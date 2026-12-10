using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.DTOs;

// Enum serializzati come stringa (nome del valore). Date in ISO 8601 UTC.

// ── Produzioni ──────────────────────────────────────────────────────────────
public record ProductionDto(
    Guid Id, string Title, string? AlternativeTitle, string? Company, string? Author, string? Director,
    string? Cast, string? ShortDescription, string? Synopsis, int? DurationMinutes, string? Genre,
    string Status, string? InternalNotes, DateTime CreatedAt, DateTime UpdatedAt)
{
    public static ProductionDto From(Production p) => new(p.Id, p.Title, p.AlternativeTitle, p.Company, p.Author,
        p.Director, p.Cast, p.ShortDescription, p.Synopsis, p.DurationMinutes, p.Genre, p.Status, p.InternalNotes,
        p.CreatedAt, p.UpdatedAt);
}

public record ProductionRequest(
    string Title, string Status, string? AlternativeTitle, string? Company, string? Author, string? Director,
    string? Cast, string? ShortDescription, string? Synopsis, int? DurationMinutes, string? Genre,
    string? InternalNotes);

// ── Campagne ────────────────────────────────────────────────────────────────
public record CampaignDto(
    Guid Id, string Name, Guid ProductionId, string? ProductionTitle, string? Territory, string? Strategy,
    string? Manager, string? Objectives, string Status, DateTime CreatedAt, DateTime UpdatedAt)
{
    public static CampaignDto From(Campaign c, string? productionTitle) => new(c.Id, c.Name, c.ProductionId,
        productionTitle, c.Territory, c.Strategy, c.Manager, c.Objectives, c.Status, c.CreatedAt, c.UpdatedAt);
}

public record CampaignRequest(
    string Name, Guid ProductionId, string Status, string? Territory, string? Strategy, string? Manager,
    string? Objectives);

// ── Organizzazioni ──────────────────────────────────────────────────────────
public record OrganizationSummaryDto(
    Guid Id, string Name, IReadOnlyList<string> Categories, string? City, string? Province, string? Region,
    Reliability Reliability, DateTime? VerifiedAt, IReadOnlyList<Guid> CampaignIds)
{
    public static OrganizationSummaryDto From(CrmOrganization o) => new(o.Id, o.Name, o.Categories, o.City,
        o.Province, o.Region, o.Reliability, o.VerifiedAt, o.CampaignLinks.Select(l => l.CampaignId).ToList());
}

public record OrganizationDto(
    Guid Id, string Name, IReadOnlyList<string> Categories, string? Address, string? PostalCode, string? City,
    string? Province, string? Region, string? Country, string? Website, string? Email, string? Phone,
    int? Capacity, string? SpacesAndTech, string? Programming, string? CodiceFiscale, string? SourceUrl,
    string? SourceText, DateTime? VerifiedAt, Reliability Reliability, string? Notes, string? TeatroContactName,
    IReadOnlyList<Guid> CampaignIds, DateTime CreatedAt, DateTime UpdatedAt)
{
    public static OrganizationDto From(CrmOrganization o) => new(o.Id, o.Name, o.Categories, o.Address,
        o.PostalCode, o.City, o.Province, o.Region, o.Country, o.Website, o.Email, o.Phone, o.Capacity,
        o.SpacesAndTech, o.Programming, o.CodiceFiscale, o.SourceUrl, o.SourceText, o.VerifiedAt, o.Reliability,
        o.Notes, o.TeatroContactName, o.CampaignLinks.Select(l => l.CampaignId).ToList(), o.CreatedAt, o.UpdatedAt);
}

public record OrganizationDetailDto(
    OrganizationDto Organization, IReadOnlyList<ContactDto> Contacts, IReadOnlyList<OpportunitySummaryDto> Opportunities);

public record OrganizationRequest(
    string Name, IReadOnlyList<string>? Categories, string? Address, string? PostalCode, string? City,
    string? Province, string? Region, string? Country, string? Website, string? Email, string? Phone,
    int? Capacity, string? SpacesAndTech, string? Programming, string? CodiceFiscale, string? SourceUrl,
    string? SourceText, DateTime? VerifiedAt, Reliability? Reliability, string? Notes,
    IReadOnlyList<Guid>? CampaignIds);

/// <summary>Importa un TeatroContact (scraper) come organizzazione; CampaignIds facoltativo.</summary>
public record ImportTeatroRequest(string TeatroName, IReadOnlyList<Guid>? CampaignIds);

// ── Referenti ───────────────────────────────────────────────────────────────
public record ContactDto(
    Guid Id, string FirstName, string LastName, string? Role, Guid OrganizationId, string? Email, string? Phone,
    string? SourceText, string? Notes, DateTime CreatedAt, DateTime UpdatedAt)
{
    public static ContactDto From(CrmContact c) => new(c.Id, c.FirstName, c.LastName, c.Role, c.OrganizationId,
        c.Email, c.Phone, c.SourceText, c.Notes, c.CreatedAt, c.UpdatedAt);
}

public record ContactRequest(
    string FirstName, string LastName, Guid OrganizationId, string? Role, string? Email, string? Phone,
    string? SourceText, string? Notes);

// ── Opportunita' ────────────────────────────────────────────────────────────
public record OpportunitySummaryDto(
    Guid Id, Guid CampaignId, string CampaignName, Guid OrganizationId, string OrganizationName,
    OpportunityStage Stage, OpportunityPriority Priority, int? Probability, decimal? ExpectedValue,
    decimal? ExpectedMargin, DateTime? LastContactDate, string? NextAction, DateTime? NextActionDate,
    Reliability OrganizationReliability)
{
    public static OpportunitySummaryDto From(OpportunityOverview v) => new(v.Opportunity.Id, v.Opportunity.CampaignId,
        v.CampaignName, v.Opportunity.OrganizationId, v.OrganizationName, v.Opportunity.Stage, v.Opportunity.Priority,
        v.Opportunity.Probability, v.Opportunity.ExpectedValue, v.Opportunity.ExpectedMargin,
        v.Opportunity.LastContactDate, v.Opportunity.NextAction, v.Opportunity.NextActionDate,
        v.OrganizationReliability);
}

public record StageChangeDto(
    Guid Id, DateTime ChangedAt, string? OwnerId, OpportunityStage? FromStage, OpportunityStage ToStage, string? Note)
{
    public static StageChangeDto From(OpportunityStageChange s) => new(s.Id, s.ChangedAt, s.OwnerId, s.FromStage,
        s.ToStage, s.Note);
}

public record OpportunityContactDto(Guid ContactId, string? Role, ContactDto? Contact);

public record ActivityDto(
    Guid Id, Guid OpportunityId, ActivityType Type, string Title, DateTime? ActivityAt, DateTime? DueAt,
    ActivityStatus Status, string? Outcome, string? Notes, DateTime CreatedAt, DateTime UpdatedAt,
    bool IsNextAction, bool IsSuggested)
{
    public static ActivityDto From(OpportunityActivity a) => new(a.Id, a.OpportunityId, a.Type, a.Title,
        a.ActivityAt, a.DueAt, a.Status, a.Outcome, a.Notes, a.CreatedAt, a.UpdatedAt, a.IsNextAction, a.IsSuggested);
}

/// <summary>Attivita' con il contesto (opportunita', organizzazione, campagna) per le liste trasversali.</summary>
public record ActivityOverviewDto(
    ActivityDto Activity, Guid CampaignId, string CampaignName, Guid OrganizationId, string OrganizationName)
{
    public static ActivityOverviewDto From(ActivityOverview v) => new(ActivityDto.From(v.Activity), v.CampaignId,
        v.CampaignName, v.OrganizationId, v.OrganizationName);
}

public record OpportunityDto(
    Guid Id, Guid CampaignId, string CampaignName, Guid OrganizationId, string OrganizationName,
    OpportunityStage Stage, OpportunityPriority Priority, int? Probability, decimal? ExpectedValue,
    decimal? ExpectedCosts, decimal? ExpectedMargin, DateTime? FirstContactDate, DateTime? LastContactDate,
    string? NextAction, DateTime? NextActionDate, string? LossReason, string? LeadSource, string? Notes,
    DateTime CreatedAt, DateTime UpdatedAt)
{
    public static OpportunityDto From(Opportunity o, string campaignName, string organizationName) => new(o.Id,
        o.CampaignId, campaignName, o.OrganizationId, organizationName, o.Stage, o.Priority, o.Probability,
        o.ExpectedValue, o.ExpectedCosts, o.ExpectedMargin, o.FirstContactDate, o.LastContactDate, o.NextAction,
        o.NextActionDate, o.LossReason, o.LeadSource, o.Notes, o.CreatedAt, o.UpdatedAt);
}

public record OpportunityDetailDto(
    OpportunityDto Opportunity, IReadOnlyList<StageChangeDto> StageHistory,
    IReadOnlyList<OpportunityContactDto> Contacts, IReadOnlyList<ActivityDto> Activities);

public record OpportunityRequest(
    Guid CampaignId, Guid OrganizationId, OpportunityPriority? Priority, int? Probability, decimal? ExpectedValue,
    decimal? ExpectedCosts, DateTime? FirstContactDate, DateTime? LastContactDate, string? NextAction,
    DateTime? NextActionDate, string? LeadSource, string? Notes, IReadOnlyList<OpportunityContactRequest>? Contacts);

public record OpportunityContactRequest(Guid ContactId, string? Role);

public record ChangeStageRequest(OpportunityStage Stage, string? Note, string? LossReason);

public record ActivityRequest(
    ActivityType Type, string Title, DateTime? ActivityAt, DateTime? DueAt, ActivityStatus? Status,
    string? Outcome, string? Notes);

/// <summary>"Da fare": scadute (prima di oggi), oggi, resto della settimana (fino a 7 giorni).</summary>
public record TodoDto(
    IReadOnlyList<ActivityOverviewDto> Overdue, IReadOnlyList<ActivityOverviewDto> Today,
    IReadOnlyList<ActivityOverviewDto> Week);
