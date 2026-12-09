using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Interfaces;

public record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public record OrganizationFilter(
    Guid? CampaignId = null, string? Category = null, string? Region = null,
    Reliability? Reliability = null, string? Text = null, int Page = 1, int PageSize = 25);

public record OpportunityFilter(
    Guid? CampaignId = null, OpportunityStage? Stage = null, OpportunityPriority? Priority = null,
    Guid? OrganizationId = null);

public record OpportunityOverview(Opportunity Opportunity, string CampaignName, string OrganizationName);

public record ActivityOverview(
    OpportunityActivity Activity, Guid CampaignId, string CampaignName, Guid OrganizationId, string OrganizationName);

public interface IProductionRepository
{
    Task<IReadOnlyList<Production>> GetAllAsync(CancellationToken ct = default);
    Task<Production?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(Production production, CancellationToken ct = default);
    Task UpdateAsync(Production production, CancellationToken ct = default);
}

public interface ICampaignRepository
{
    Task<IReadOnlyList<Campaign>> GetAllAsync(CancellationToken ct = default);
    Task<Campaign?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(Campaign campaign, CancellationToken ct = default);
    Task UpdateAsync(Campaign campaign, CancellationToken ct = default);
}

public interface ICrmOrganizationRepository
{
    Task<PagedResult<CrmOrganization>> SearchAsync(OrganizationFilter filter, CancellationToken ct = default);
    /// <summary>Carica l'organizzazione con i collegamenti alle campagne (tracciata).</summary>
    Task<CrmOrganization?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<CrmOrganization?> GetByTeatroContactNameAsync(string teatroName, CancellationToken ct = default);
    Task<bool> CodiceFiscaleInUseAsync(string codiceFiscale, Guid? exceptId, CancellationToken ct = default);
    Task<bool> ExistsAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(CrmOrganization organization, CancellationToken ct = default);
    Task UpdateAsync(CrmOrganization organization, CancellationToken ct = default);
}

public interface ICrmContactRepository
{
    Task<IReadOnlyList<CrmContact>> GetByOrganizationAsync(Guid organizationId, CancellationToken ct = default);
    Task<IReadOnlyList<CrmContact>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct = default);
    Task<CrmContact?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(CrmContact contact, CancellationToken ct = default);
    Task UpdateAsync(CrmContact contact, CancellationToken ct = default);
    Task DeleteAsync(CrmContact contact, CancellationToken ct = default);
}

public interface IOpportunityRepository
{
    Task<IReadOnlyList<OpportunityOverview>> SearchAsync(OpportunityFilter filter, CancellationToken ct = default);
    /// <summary>Carica l'opportunita' con storico fasi, referenti e attivita' (tracciata).</summary>
    Task<Opportunity?> GetDetailAsync(Guid id, CancellationToken ct = default);
    Task<bool> ExistsForAsync(Guid campaignId, Guid organizationId, CancellationToken ct = default);
    Task<IReadOnlyList<ActivityOverview>> GetActivitiesDueAsync(string due, DateTime nowUtc, CancellationToken ct = default);
    Task AddAsync(Opportunity opportunity, CancellationToken ct = default);
    /// <summary>Persiste le modifiche dell'aggregato tracciato (fasi, referenti, attivita' incluse).</summary>
    Task SaveAsync(CancellationToken ct = default);
}
