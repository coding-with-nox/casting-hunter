using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CastingRadar.Infrastructure.Persistence.Repositories;

public class ProductionRepository(CastingRadarDbContext db) : IProductionRepository
{
    public async Task<IReadOnlyList<Production>> GetAllAsync(CancellationToken ct = default) =>
        await db.Productions.OrderBy(p => p.Title).ToListAsync(ct);

    public Task<Production?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Productions.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task AddAsync(Production production, CancellationToken ct = default)
    {
        db.Productions.Add(production);
        await db.SaveChangesAsync(ct);
    }

    public Task UpdateAsync(Production production, CancellationToken ct = default) => db.SaveChangesAsync(ct);
}

public class CampaignRepository(CastingRadarDbContext db) : ICampaignRepository
{
    public async Task<IReadOnlyList<Campaign>> GetAllAsync(CancellationToken ct = default) =>
        await db.Campaigns.OrderBy(c => c.Name).ToListAsync(ct);

    public Task<Campaign?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Campaigns.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task AddAsync(Campaign campaign, CancellationToken ct = default)
    {
        db.Campaigns.Add(campaign);
        await db.SaveChangesAsync(ct);
    }

    public Task UpdateAsync(Campaign campaign, CancellationToken ct = default) => db.SaveChangesAsync(ct);
}

public class CrmOrganizationRepository(CastingRadarDbContext db) : ICrmOrganizationRepository
{
    public async Task<PagedResult<CrmOrganization>> SearchAsync(OrganizationFilter f, CancellationToken ct = default)
    {
        var page = Math.Max(1, f.Page);
        var size = Math.Clamp(f.PageSize, 1, 200);

        var q = db.CrmOrganizations.AsNoTracking().Include(o => o.CampaignLinks).AsQueryable();
        if (f.CampaignId is { } cid) q = q.Where(o => o.CampaignLinks.Any(l => l.CampaignId == cid));
        if (f.Reliability is { } rel) q = q.Where(o => o.Reliability == rel);
        if (!string.IsNullOrWhiteSpace(f.Region))
        {
            var r = f.Region.Trim().ToLower();
            q = q.Where(o => o.Region != null && o.Region.ToLower() == r);
        }
        if (!string.IsNullOrWhiteSpace(f.Province))
        {
            var pr = f.Province.Trim().ToLower();
            q = q.Where(o => o.Province != null && o.Province.ToLower() == pr);
        }
        if (!string.IsNullOrWhiteSpace(f.Text))
        {
            var t = f.Text.Trim().ToLower();
            q = q.Where(o => o.Name.ToLower().Contains(t)
                || (o.City != null && o.City.ToLower().Contains(t))
                || (o.Notes != null && o.Notes.ToLower().Contains(t)));
        }
        // sort: name (default) | city | province | region | reliability | updated. Parita' risolte per nome.
        var desc = f.Descending;
        IOrderedQueryable<CrmOrganization> ordered = (f.Sort?.Trim().ToLowerInvariant()) switch
        {
            "city" => desc ? q.OrderByDescending(o => o.City) : q.OrderBy(o => o.City),
            "province" => desc ? q.OrderByDescending(o => o.Province) : q.OrderBy(o => o.Province),
            "region" => desc ? q.OrderByDescending(o => o.Region) : q.OrderBy(o => o.Region),
            "reliability" => desc ? q.OrderByDescending(o => o.Reliability) : q.OrderBy(o => o.Reliability),
            "updated" => desc ? q.OrderByDescending(o => o.UpdatedAt) : q.OrderBy(o => o.UpdatedAt),
            _ => desc ? q.OrderByDescending(o => o.Name) : q.OrderBy(o => o.Name),
        };
        q = ordered.ThenBy(o => o.Name);

        if (!string.IsNullOrWhiteSpace(f.Category))
        {
            // Le categorie sono salvate come JSON: il filtro si applica in memoria (volumi CRM contenuti).
            var cat = f.Category.Trim();
            var all = (await q.ToListAsync(ct))
                .Where(o => o.Categories.Any(c => string.Equals(c, cat, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            return new PagedResult<CrmOrganization>(all.Skip((page - 1) * size).Take(size).ToList(), all.Count, page, size);
        }

        var total = await q.CountAsync(ct);
        var items = await q.Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new PagedResult<CrmOrganization>(items, total, page, size);
    }

    public Task<CrmOrganization?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.CrmOrganizations.Include(o => o.CampaignLinks).FirstOrDefaultAsync(o => o.Id == id, ct);

    public Task<CrmOrganization?> GetByTeatroContactNameAsync(string teatroName, CancellationToken ct = default) =>
        db.CrmOrganizations.Include(o => o.CampaignLinks).FirstOrDefaultAsync(o => o.TeatroContactName == teatroName, ct);

    public Task<bool> CodiceFiscaleInUseAsync(string codiceFiscale, Guid? exceptId, CancellationToken ct = default) =>
        db.CrmOrganizations.AnyAsync(o => o.CodiceFiscale == codiceFiscale && (exceptId == null || o.Id != exceptId), ct);

    public async Task<IReadOnlyList<CrmOrganization>> GetAllAsync(CancellationToken ct = default) =>
        await db.CrmOrganizations.AsNoTracking().Include(o => o.CampaignLinks).OrderBy(o => o.Name).ToListAsync(ct);

    public async Task<IReadOnlyList<CrmOrganization>> FindByEmailsAsync(IEnumerable<string> emailsLower, CancellationToken ct = default)
    {
        var list = emailsLower.Where(e => !string.IsNullOrWhiteSpace(e)).Distinct().ToList();
        if (list.Count == 0) return [];
        return await db.CrmOrganizations.AsNoTracking()
            .Where(o => o.Email != null && list.Contains(o.Email.ToLower())).ToListAsync(ct);
    }

    public async Task<Guid?> FindIdByCodiceFiscaleAsync(string codiceFiscale, Guid? exceptId, CancellationToken ct = default) =>
        await db.CrmOrganizations.Where(o => o.CodiceFiscale == codiceFiscale && (exceptId == null || o.Id != exceptId))
            .Select(o => (Guid?)o.Id).FirstOrDefaultAsync(ct);

    public Task<bool> ExistsAsync(Guid id, CancellationToken ct = default) =>
        db.CrmOrganizations.AnyAsync(o => o.Id == id, ct);

    public async Task AddAsync(CrmOrganization organization, CancellationToken ct = default)
    {
        db.CrmOrganizations.Add(organization);
        await db.SaveChangesAsync(ct);
    }

    public Task UpdateAsync(CrmOrganization organization, CancellationToken ct = default) => db.SaveChangesAsync(ct);
}

public class CrmContactRepository(CastingRadarDbContext db) : ICrmContactRepository
{
    public async Task<IReadOnlyList<CrmContact>> GetByOrganizationAsync(Guid organizationId, CancellationToken ct = default) =>
        await db.CrmContacts.AsNoTracking().Where(c => c.OrganizationId == organizationId)
            .OrderBy(c => c.LastName).ThenBy(c => c.FirstName).ToListAsync(ct);

    public async Task<IReadOnlyList<CrmContact>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct = default)
    {
        var list = ids.Distinct().ToList();
        return await db.CrmContacts.AsNoTracking().Where(c => list.Contains(c.Id)).ToListAsync(ct);
    }

    public Task<CrmContact?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.CrmContacts.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<CrmContact>> GetAllAsync(CancellationToken ct = default) =>
        await db.CrmContacts.AsNoTracking().OrderBy(c => c.LastName).ThenBy(c => c.FirstName).ToListAsync(ct);

    public async Task<IReadOnlyList<CrmContact>> FindByEmailsAsync(IEnumerable<string> emailsLower, CancellationToken ct = default)
    {
        var list = emailsLower.Where(e => !string.IsNullOrWhiteSpace(e)).Distinct().ToList();
        if (list.Count == 0) return [];
        return await db.CrmContacts.AsNoTracking()
            .Where(c => c.Email != null && list.Contains(c.Email.ToLower())).ToListAsync(ct);
    }

    public async Task AddAsync(CrmContact contact, CancellationToken ct = default)
    {
        db.CrmContacts.Add(contact);
        await db.SaveChangesAsync(ct);
    }

    public Task UpdateAsync(CrmContact contact, CancellationToken ct = default) => db.SaveChangesAsync(ct);

    public async Task DeleteAsync(CrmContact contact, CancellationToken ct = default)
    {
        db.CrmContacts.Remove(contact);
        await db.SaveChangesAsync(ct);
    }
}

public class OpportunityRepository(CastingRadarDbContext db) : IOpportunityRepository
{
    public async Task<IReadOnlyList<OpportunityOverview>> SearchAsync(OpportunityFilter f, CancellationToken ct = default)
    {
        var q = db.Opportunities.AsNoTracking().AsQueryable();
        if (f.CampaignId is { } c) q = q.Where(o => o.CampaignId == c);
        if (f.Stage is { } s) q = q.Where(o => o.Stage == s);
        if (f.Priority is { } p) q = q.Where(o => o.Priority == p);
        if (f.OrganizationId is { } org) q = q.Where(o => o.OrganizationId == org);

        var orgs = db.CrmOrganizations.AsNoTracking().AsQueryable();
        if (f.OrganizationReliability is { } rel) orgs = orgs.Where(x => x.Reliability == rel);

        var rows = await (from o in q
                          join camp in db.Campaigns on o.CampaignId equals camp.Id
                          join og in orgs on o.OrganizationId equals og.Id
                          orderby o.UpdatedAt descending
                          select new { o, Campaign = camp.Name, Org = og.Name, og.Reliability }).ToListAsync(ct);
        return rows.Select(r => new OpportunityOverview(r.o, r.Campaign, r.Org, r.Reliability)).ToList();
    }

    public Task<Opportunity?> GetDetailAsync(Guid id, CancellationToken ct = default) =>
        db.Opportunities
            .Include(o => o.StageChanges)
            .Include(o => o.Contacts)
            .Include(o => o.Activities)
            .AsSplitQuery()
            .FirstOrDefaultAsync(o => o.Id == id, ct);

    public Task<bool> ExistsAsync(Guid id, CancellationToken ct = default) =>
        db.Opportunities.AnyAsync(o => o.Id == id, ct);

    public async Task<Guid?> FindIdForAsync(Guid campaignId, Guid organizationId, CancellationToken ct = default) =>
        await db.Opportunities.Where(o => o.CampaignId == campaignId && o.OrganizationId == organizationId)
            .Select(o => (Guid?)o.Id).FirstOrDefaultAsync(ct);

    public Task<bool> ExistsForAsync(Guid campaignId, Guid organizationId, CancellationToken ct = default) =>
        db.Opportunities.AnyAsync(o => o.CampaignId == campaignId && o.OrganizationId == organizationId, ct);

    public async Task<IReadOnlyList<ActivityOverview>> GetActivitiesInRangeAsync(DateTime? fromUtc, DateTime? toUtc, CancellationToken ct = default)
    {
        var open = db.OpportunityActivities.AsNoTracking()
            .Where(a => a.DueAt != null && (a.Status == ActivityStatus.DaFare || a.Status == ActivityStatus.InCorso));

        if (fromUtc is { } from) open = open.Where(a => a.DueAt >= from);
        if (toUtc is { } to) open = open.Where(a => a.DueAt < to);

        var rows = await (from a in open
                          join o in db.Opportunities on a.OpportunityId equals o.Id
                          join camp in db.Campaigns on o.CampaignId equals camp.Id
                          join og in db.CrmOrganizations on o.OrganizationId equals og.Id
                          orderby a.DueAt
                          select new { a, o.CampaignId, Campaign = camp.Name, o.OrganizationId, Org = og.Name }).ToListAsync(ct);
        return rows.Select(r => new ActivityOverview(r.a, r.CampaignId, r.Campaign, r.OrganizationId, r.Org)).ToList();
    }

    public async Task<IReadOnlyList<Opportunity>> GetAllWithHistoryAsync(Guid? campaignId = null, CancellationToken ct = default)
    {
        var q = db.Opportunities.AsNoTracking().Include(o => o.StageChanges).AsSplitQuery().AsQueryable();
        if (campaignId is { } c) q = q.Where(o => o.CampaignId == c);
        return await q.ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Opportunity>> GetOpenForRulesAsync(CancellationToken ct = default) =>
        await db.Opportunities
            .Where(o => o.Stage != OpportunityStage.Confermato && o.Stage != OpportunityStage.Perso)
            .Include(o => o.StageChanges)
            .Include(o => o.Activities)
            .AsSplitQuery()
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Opportunity>> FindForEmailLinkAsync(IEnumerable<Guid> contactIds,
        IEnumerable<Guid> organizationIds, CancellationToken ct = default)
    {
        var cs = contactIds.Distinct().ToList();
        var os = organizationIds.Distinct().ToList();
        if (cs.Count == 0 && os.Count == 0) return [];
        return await db.Opportunities.AsNoTracking().Include(o => o.Contacts)
            .Where(o => os.Contains(o.OrganizationId) || o.Contacts.Any(x => cs.Contains(x.ContactId)))
            .ToListAsync(ct);
    }

    public async Task AddAsync(Opportunity opportunity, CancellationToken ct = default)
    {
        db.Opportunities.Add(opportunity);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
