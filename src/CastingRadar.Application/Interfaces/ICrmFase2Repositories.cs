using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Interfaces;

public interface IProposalRepository
{
    Task<IReadOnlyList<EconomicProposal>> ListAsync(Guid opportunityId, CancellationToken ct = default);
    Task<IReadOnlyList<EconomicProposal>> ListAllAsync(CancellationToken ct = default);
    Task<EconomicProposal?> GetAsync(Guid id, CancellationToken ct = default);
    Task<int> NextVersionAsync(Guid opportunityId, CancellationToken ct = default);
    Task AddAsync(EconomicProposal proposal, CancellationToken ct = default);
    Task SaveAsync(CancellationToken ct = default);
}

/// <summary>Replica con il contesto (ingaggio, opportunita', campagna, organizzazione) per calendario ed export.</summary>
public record ReplicaOverview(
    Replica Replica, Guid EngagementId, string EngagementTitle, string? EngagementVenue, Guid OpportunityId,
    string CampaignName, string OrganizationName);

public interface IEngagementRepository
{
    Task<IReadOnlyList<Engagement>> ListByOpportunityAsync(Guid opportunityId, CancellationToken ct = default);
    /// <summary>Carica l'ingaggio con le repliche (tracciato).</summary>
    Task<Engagement?> GetAsync(Guid id, CancellationToken ct = default);
    Task<ReplicaOverview?> GetReplicaAsync(Guid replicaId, CancellationToken ct = default);
    /// <summary>Repliche con inizio in [fromUtc, toUtc) (estremi facoltativi), escluse quelle annullate se richiesto.</summary>
    Task<IReadOnlyList<ReplicaOverview>> GetReplicasInRangeAsync(DateTime? fromUtc, DateTime? toUtc, bool includeCancelled,
        CancellationToken ct = default);
    /// <summary>UID .ics gia' presenti tra quelli indicati (dedup in importazione).</summary>
    Task<ISet<string>> GetExistingIcsUidsAsync(IEnumerable<string> uids, CancellationToken ct = default);
    Task AddAsync(Engagement engagement, CancellationToken ct = default);
    Task SaveAsync(CancellationToken ct = default);
    Task DeleteAsync(Engagement engagement, CancellationToken ct = default);
}

public interface IMaterialRepository
{
    Task<IReadOnlyList<Material>> ListAsync(Guid? productionId, Guid? opportunityId, CancellationToken ct = default);
    Task<Material?> GetAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(Material material, CancellationToken ct = default);
    Task SaveAsync(CancellationToken ct = default);
    Task DeleteAsync(Material material, CancellationToken ct = default);
}

public record EmailFilter(Guid? OpportunityId = null, Guid? ContactId = null, bool? Unlinked = null, string? Text = null,
    int Page = 1, int PageSize = 25);

public interface IEmailRepository
{
    /// <summary>Riga di configurazione IMAP (tracciata) o null se mai salvata.</summary>
    Task<ImapSettings?> GetSettingsAsync(CancellationToken ct = default);
    Task AddSettingsAsync(ImapSettings settings, CancellationToken ct = default);
    Task SaveAsync(CancellationToken ct = default);

    Task<ISet<string>> GetKnownMessageIdsAsync(DateTime sinceUtc, CancellationToken ct = default);
    /// <summary>Messaggi gia' importati con questi Message-Id o ThreadKey (per ereditare il collegamento).</summary>
    Task<IReadOnlyList<EmailMessage>> FindThreadAsync(IEnumerable<string> messageIdsOrThreadKeys, CancellationToken ct = default);
    Task AddMessagesAsync(IEnumerable<EmailMessage> messages, CancellationToken ct = default);
    Task<PagedResult<EmailMessage>> SearchAsync(EmailFilter filter, CancellationToken ct = default);
    Task<EmailMessage?> GetMessageAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<EmailTemplate>> ListTemplatesAsync(CancellationToken ct = default);
    Task<EmailTemplate?> GetTemplateAsync(Guid id, CancellationToken ct = default);
    Task AddTemplateAsync(EmailTemplate template, CancellationToken ct = default);
    Task DeleteTemplateAsync(EmailTemplate template, CancellationToken ct = default);
}
