using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CastingRadar.Infrastructure.Persistence.Repositories;

public class ProposalRepository(CastingRadarDbContext db) : IProposalRepository
{
    public async Task<IReadOnlyList<EconomicProposal>> ListAsync(Guid opportunityId, CancellationToken ct = default) =>
        await db.EconomicProposals.AsNoTracking().Where(p => p.OpportunityId == opportunityId)
            .OrderByDescending(p => p.Version).ToListAsync(ct);

    public async Task<IReadOnlyList<EconomicProposal>> ListAllAsync(CancellationToken ct = default) =>
        await db.EconomicProposals.AsNoTracking().ToListAsync(ct);

    public Task<EconomicProposal?> GetAsync(Guid id, CancellationToken ct = default) =>
        db.EconomicProposals.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<int> NextVersionAsync(Guid opportunityId, CancellationToken ct = default) =>
        (await db.EconomicProposals.Where(p => p.OpportunityId == opportunityId)
            .Select(p => (int?)p.Version).MaxAsync(ct) ?? 0) + 1;

    public async Task AddAsync(EconomicProposal proposal, CancellationToken ct = default)
    {
        db.EconomicProposals.Add(proposal);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}

public class EngagementRepository(CastingRadarDbContext db) : IEngagementRepository
{
    public async Task<IReadOnlyList<Engagement>> ListByOpportunityAsync(Guid opportunityId, CancellationToken ct = default) =>
        await db.Engagements.AsNoTracking().Include(e => e.Replicas).Where(e => e.OpportunityId == opportunityId)
            .OrderBy(e => e.CreatedAt).ToListAsync(ct);

    public Task<Engagement?> GetAsync(Guid id, CancellationToken ct = default) =>
        db.Engagements.Include(e => e.Replicas).FirstOrDefaultAsync(e => e.Id == id, ct);

    private async Task<List<ReplicaOverview>> LoadOverview(IQueryable<Replica> replicas, CancellationToken ct)
    {
        var rows = await (from r in replicas
                          join e in db.Engagements on r.EngagementId equals e.Id
                          join o in db.Opportunities on e.OpportunityId equals o.Id
                          join c in db.Campaigns on o.CampaignId equals c.Id
                          join g in db.CrmOrganizations on o.OrganizationId equals g.Id
                          select new { r, EngId = e.Id, e.Title, e.Venue, OppId = o.Id, Campaign = c.Name, Org = g.Name })
            .ToListAsync(ct);
        return rows.Select(x => new ReplicaOverview(x.r, x.EngId, x.Title, x.Venue, x.OppId, x.Campaign, x.Org))
            .OrderBy(x => x.Replica.StartsAt).ToList();
    }

    public async Task<ReplicaOverview?> GetReplicaAsync(Guid replicaId, CancellationToken ct = default) =>
        (await LoadOverview(db.Replicas.AsNoTracking().Where(r => r.Id == replicaId), ct)).FirstOrDefault();

    public async Task<IReadOnlyList<ReplicaOverview>> GetReplicasInRangeAsync(DateTime? fromUtc, DateTime? toUtc,
        bool includeCancelled, CancellationToken ct = default)
    {
        var q = db.Replicas.AsNoTracking().AsQueryable();
        if (fromUtc is { } f) q = q.Where(r => r.StartsAt >= f);
        if (toUtc is { } t) q = q.Where(r => r.StartsAt < t);
        if (!includeCancelled) q = q.Where(r => r.Status != EngagementStatus.Annullata);
        return await LoadOverview(q, ct);
    }

    public async Task<ISet<string>> GetExistingIcsUidsAsync(IEnumerable<string> uids, CancellationToken ct = default)
    {
        var list = uids.Distinct().ToList();
        if (list.Count == 0) return new HashSet<string>();
        var found = await db.Replicas.AsNoTracking().Where(r => r.IcsUid != null && list.Contains(r.IcsUid))
            .Select(r => r.IcsUid!).ToListAsync(ct);
        var result = found.ToHashSet();

        // UID generati da noi in export ("{id}@castingradar"): reimportare il proprio file non deve duplicare le repliche.
        const string suffix = "@castingradar";
        var own = list.Where(u => u.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
                && Guid.TryParse(u[..^suffix.Length], out _))
            .ToDictionary(u => Guid.Parse(u[..^suffix.Length]), u => u);
        if (own.Count > 0)
        {
            var ids = own.Keys.ToList();
            foreach (var id in await db.Replicas.AsNoTracking().Where(r => ids.Contains(r.Id)).Select(r => r.Id).ToListAsync(ct))
                result.Add(own[id]);
        }
        return result;
    }

    public async Task AddAsync(Engagement engagement, CancellationToken ct = default)
    {
        db.Engagements.Add(engagement);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);

    public async Task DeleteAsync(Engagement engagement, CancellationToken ct = default)
    {
        db.Engagements.Remove(engagement);
        await db.SaveChangesAsync(ct);
    }
}

public class MaterialRepository(CastingRadarDbContext db) : IMaterialRepository
{
    public async Task<IReadOnlyList<Material>> ListAsync(Guid? productionId, Guid? opportunityId, CancellationToken ct = default)
    {
        var q = db.Materials.AsNoTracking().Include(m => m.Versions).AsQueryable();
        if (productionId is { } p) q = q.Where(m => m.ProductionId == p);
        if (opportunityId is { } o) q = q.Where(m => m.OpportunityId == o);
        return await q.OrderBy(m => m.Title).ToListAsync(ct);
    }

    public Task<Material?> GetAsync(Guid id, CancellationToken ct = default) =>
        db.Materials.Include(m => m.Versions).FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task AddAsync(Material material, CancellationToken ct = default)
    {
        db.Materials.Add(material);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);

    public async Task DeleteAsync(Material material, CancellationToken ct = default)
    {
        db.Materials.Remove(material);
        await db.SaveChangesAsync(ct);
    }
}

public class EmailRepository(CastingRadarDbContext db) : IEmailRepository
{
    public Task<ImapSettings?> GetSettingsAsync(CancellationToken ct = default) =>
        db.ImapSettings.OrderBy(s => s.UpdatedAt).FirstOrDefaultAsync(ct);

    public async Task AddSettingsAsync(ImapSettings settings, CancellationToken ct = default)
    {
        db.ImapSettings.Add(settings);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);

    public async Task<ISet<string>> GetKnownMessageIdsAsync(DateTime sinceUtc, CancellationToken ct = default) =>
        (await db.EmailMessages.AsNoTracking().Where(m => m.SentAt >= sinceUtc).Select(m => m.MessageId).ToListAsync(ct))
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public async Task<IReadOnlyList<EmailMessage>> FindThreadAsync(IEnumerable<string> messageIdsOrThreadKeys, CancellationToken ct = default)
    {
        var keys = messageIdsOrThreadKeys.Where(k => !string.IsNullOrWhiteSpace(k)).Distinct().ToList();
        if (keys.Count == 0) return [];
        return await db.EmailMessages.AsNoTracking()
            .Where(m => keys.Contains(m.MessageId) || keys.Contains(m.ThreadKey)).ToListAsync(ct);
    }

    public async Task AddMessagesAsync(IEnumerable<EmailMessage> messages, CancellationToken ct = default)
    {
        db.EmailMessages.AddRange(messages);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PagedResult<EmailMessage>> SearchAsync(EmailFilter f, CancellationToken ct = default)
    {
        var page = Math.Max(1, f.Page);
        var size = Math.Clamp(f.PageSize, 1, 200);
        var q = db.EmailMessages.AsNoTracking().AsQueryable();
        if (f.OpportunityId is { } o) q = q.Where(m => m.OpportunityId == o);
        if (f.ContactId is { } c) q = q.Where(m => m.ContactId == c);
        if (f.Unlinked == true) q = q.Where(m => m.OpportunityId == null && m.ContactId == null);
        if (!string.IsNullOrWhiteSpace(f.Text))
        {
            var t = f.Text.Trim().ToLower();
            q = q.Where(m => m.Subject.ToLower().Contains(t) || m.FromAddress.Contains(t));
        }
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(m => m.SentAt).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new PagedResult<EmailMessage>(items, total, page, size);
    }

    public Task<EmailMessage?> GetMessageAsync(Guid id, CancellationToken ct = default) =>
        db.EmailMessages.FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<IReadOnlyList<EmailTemplate>> ListTemplatesAsync(CancellationToken ct = default) =>
        await db.EmailTemplates.AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct);

    public Task<EmailTemplate?> GetTemplateAsync(Guid id, CancellationToken ct = default) =>
        db.EmailTemplates.FirstOrDefaultAsync(t => t.Id == id, ct);

    public async Task AddTemplateAsync(EmailTemplate template, CancellationToken ct = default)
    {
        db.EmailTemplates.Add(template);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteTemplateAsync(EmailTemplate template, CancellationToken ct = default)
    {
        db.EmailTemplates.Remove(template);
        await db.SaveChangesAsync(ct);
    }
}
