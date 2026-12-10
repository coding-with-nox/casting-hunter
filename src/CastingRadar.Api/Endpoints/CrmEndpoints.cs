using CastingRadar.Api.Auth;
using System.Security.Claims;
using CastingRadar.Application.Crm;
using CastingRadar.Application.DTOs;
using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace CastingRadar.Api.Endpoints;

public static class CrmEndpoints
{
    /// <summary>Utente corrente: claim "sub" quando Keycloak e' attivo, altrimenti null (utente unico).</summary>
    private static string? CurrentUser(HttpContext ctx) =>
        ctx.User.FindFirst("sub")?.Value ?? ctx.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    public static IEndpointRouteBuilder MapCrmEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/crm").RequireWriterOnWrites();

        // Le violazioni di regole di dominio diventano 400 con { error }.
        group.AddEndpointFilter(async (ctx, next) =>
        {
            try { return await next(ctx); }
            catch (DomainValidationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        });

        MapMeta(group);
        MapProductions(group);
        MapCampaigns(group);
        MapOrganizations(group);
        MapContacts(group);
        MapOpportunities(group);
        MapActivities(group);
        group.MapCrmFase2();
        group.MapCrmFase3();
        return app;
    }

    // -- Meta ------------------------------------------------------------------

    private static List<CrmLabel> Labels<T>(List<CrmLabel> configured) where T : struct, Enum =>
        Enum.GetNames<T>()
            .Select(n => new CrmLabel(n, configured.FirstOrDefault(c => c.Key == n)?.Label is { Length: > 0 } l ? l : n))
            .ToList();

    /// <summary>Tipo di una fase (open|won|lost): da configurazione, con valore di riserva sul dominio.</summary>
    public static string StageKind(CrmOptions o, OpportunityStage stage)
    {
        var k = o.Stages.FirstOrDefault(c => c.Key == stage.ToString())?.Kind?.Trim().ToLowerInvariant();
        if (k is "open" or "won" or "lost") return k;
        return stage switch { OpportunityStage.Confermato => "won", OpportunityStage.Perso => "lost", _ => "open" };
    }

    private static void MapMeta(RouteGroupBuilder g) =>
        g.MapGet("/meta", (IOptions<CrmOptions> opt) =>
        {
            var o = opt.Value;
            return Results.Ok(new
            {
                stages = Enum.GetValues<OpportunityStage>().Select(s =>
                {
                    var l = Labels<OpportunityStage>(o.Stages).First(x => x.Key == s.ToString());
                    return new { key = l.Key, label = l.Label, kind = StageKind(o, s) };
                }).ToList(),
                priorities = Labels<OpportunityPriority>(o.Priorities),
                activityTypes = Labels<ActivityType>(o.ActivityTypes),
                activityStatuses = Labels<ActivityStatus>(o.ActivityStatuses),
                reliabilities = Labels<Reliability>(o.Reliabilities),
                productionStatuses = o.ProductionStatuses,
                campaignStatuses = o.CampaignStatuses,
                leadSources = o.LeadSources,
                categoriesByCampaign = o.CategoriesByCampaign,
            });
        });

    // -- Produzioni ------------------------------------------------------------

    private static bool ValidStatus(List<string> allowed, string? s) =>
        allowed.Count == 0 || allowed.Contains(s ?? "", StringComparer.OrdinalIgnoreCase);

    private static void MapProductions(RouteGroupBuilder g)
    {
        var p = g.MapGroup("/productions");

        p.MapGet("", async (IProductionRepository repo, CancellationToken ct) =>
            Results.Ok((await repo.GetAllAsync(ct)).Select(ProductionDto.From)));

        p.MapGet("/{id:guid}", async (Guid id, IProductionRepository repo, CancellationToken ct) =>
            await repo.GetByIdAsync(id, ct) is { } x ? Results.Ok(ProductionDto.From(x)) : Results.NotFound());

        p.MapPost("", async ([FromBody] ProductionRequest r, HttpContext http, IProductionRepository repo,
            IOptions<CrmOptions> opt, CancellationToken ct) =>
        {
            if (!ValidStatus(opt.Value.ProductionStatuses, r.Status)) return Results.BadRequest(new { error = "Stato produzione non valido." });
            var x = Production.Create(r.Title, r.Status, r.Company, r.Author, r.Director, r.Cast, r.AlternativeTitle,
                r.ShortDescription, r.Synopsis, r.DurationMinutes, r.Genre, r.InternalNotes, CurrentUser(http));
            await repo.AddAsync(x, ct);
            return Results.Created($"/api/crm/productions/{x.Id}", ProductionDto.From(x));
        });

        p.MapPut("/{id:guid}", async (Guid id, [FromBody] ProductionRequest r, IProductionRepository repo,
            IOptions<CrmOptions> opt, CancellationToken ct) =>
        {
            var x = await repo.GetByIdAsync(id, ct);
            if (x is null) return Results.NotFound();
            if (!ValidStatus(opt.Value.ProductionStatuses, r.Status)) return Results.BadRequest(new { error = "Stato produzione non valido." });
            x.Update(r.Title, r.Status, r.Company, r.Author, r.Director, r.Cast, r.AlternativeTitle,
                r.ShortDescription, r.Synopsis, r.DurationMinutes, r.Genre, r.InternalNotes);
            await repo.UpdateAsync(x, ct);
            return Results.Ok(ProductionDto.From(x));
        });
    }

    // -- Campagne --------------------------------------------------------------

    private static void MapCampaigns(RouteGroupBuilder g)
    {
        var c = g.MapGroup("/campaigns");

        c.MapGet("", async (ICampaignRepository repo, IProductionRepository prods, CancellationToken ct) =>
        {
            var titles = (await prods.GetAllAsync(ct)).ToDictionary(p => p.Id, p => p.Title);
            return Results.Ok((await repo.GetAllAsync(ct))
                .Select(x => CampaignDto.From(x, titles.GetValueOrDefault(x.ProductionId))));
        });

        c.MapGet("/{id:guid}", async (Guid id, ICampaignRepository repo, IProductionRepository prods, CancellationToken ct) =>
        {
            var x = await repo.GetByIdAsync(id, ct);
            if (x is null) return Results.NotFound();
            return Results.Ok(CampaignDto.From(x, (await prods.GetByIdAsync(x.ProductionId, ct))?.Title));
        });

        c.MapPost("", async ([FromBody] CampaignRequest r, HttpContext http, ICampaignRepository repo,
            IProductionRepository prods, IOptions<CrmOptions> opt, CancellationToken ct) =>
        {
            var prod = await prods.GetByIdAsync(r.ProductionId, ct);
            if (prod is null) return Results.BadRequest(new { error = "Produzione non trovata." });
            if (!ValidStatus(opt.Value.CampaignStatuses, r.Status)) return Results.BadRequest(new { error = "Stato campagna non valido." });
            var x = Campaign.Create(r.Name, r.ProductionId, r.Status, r.Territory, r.Strategy, r.Manager, r.Objectives, CurrentUser(http));
            await repo.AddAsync(x, ct);
            return Results.Created($"/api/crm/campaigns/{x.Id}", CampaignDto.From(x, prod.Title));
        });

        c.MapPut("/{id:guid}", async (Guid id, [FromBody] CampaignRequest r, ICampaignRepository repo,
            IProductionRepository prods, IOptions<CrmOptions> opt, CancellationToken ct) =>
        {
            var x = await repo.GetByIdAsync(id, ct);
            if (x is null) return Results.NotFound();
            var prod = await prods.GetByIdAsync(r.ProductionId, ct);
            if (prod is null) return Results.BadRequest(new { error = "Produzione non trovata." });
            if (!ValidStatus(opt.Value.CampaignStatuses, r.Status)) return Results.BadRequest(new { error = "Stato campagna non valido." });
            x.Update(r.Name, r.ProductionId, r.Status, r.Territory, r.Strategy, r.Manager, r.Objectives);
            await repo.UpdateAsync(x, ct);
            return Results.Ok(CampaignDto.From(x, prod.Title));
        });
    }

    // -- Organizzazioni --------------------------------------------------------

    private static async Task<bool> AllCampaignsExist(ICampaignRepository repo, IEnumerable<Guid>? ids, CancellationToken ct)
    {
        if (ids is null) return true;
        var existing = (await repo.GetAllAsync(ct)).Select(c => c.Id).ToHashSet();
        return ids.All(existing.Contains);
    }

    private static void ApplyOrganization(CrmOrganization org, OrganizationRequest r)
    {
        org.Update(r.Name, r.Categories, r.Address, r.PostalCode, r.City, r.Province, r.Region, r.Country, r.Website,
            r.Email, r.Phone, r.Capacity, r.SpacesAndTech, r.Programming, r.CodiceFiscale, r.SourceUrl, r.SourceText,
            r.VerifiedAt, r.Reliability ?? Reliability.DaVerificare, r.Notes);
        if (r.CampaignIds is not null) org.SetCampaigns(r.CampaignIds);
    }

    private static void MapOrganizations(RouteGroupBuilder g)
    {
        var o = g.MapGroup("/organizations");

        // Filtri: campaignId, category, region, province, reliability, q (testo), page, pageSize.
        // Ordinamento: sort = name|city|province|region|reliability|updated, dir = asc|desc.
        o.MapGet("", async (ICrmOrganizationRepository repo, Guid? campaignId, string? category, string? region,
            string? province, Reliability? reliability, string? q, string? sort, string? dir, int? page, int? pageSize,
            CancellationToken ct) =>
        {
            var res = await repo.SearchAsync(new OrganizationFilter(campaignId, category, region, reliability, q,
                page ?? 1, pageSize ?? 25, province, sort, string.Equals(dir, "desc", StringComparison.OrdinalIgnoreCase)), ct);
            return Results.Ok(new PagedResult<OrganizationSummaryDto>(
                res.Items.Select(OrganizationSummaryDto.From).ToList(), res.Total, res.Page, res.PageSize));
        });

        o.MapGet("/{id:guid}", async (Guid id, ICrmOrganizationRepository repo, ICrmContactRepository contacts,
            IOpportunityRepository opps, CancellationToken ct) =>
        {
            var org = await repo.GetByIdAsync(id, ct);
            if (org is null) return Results.NotFound();
            var cs = await contacts.GetByOrganizationAsync(id, ct);
            var os = await opps.SearchAsync(new OpportunityFilter(OrganizationId: id), ct);
            return Results.Ok(new OrganizationDetailDto(OrganizationDto.From(org),
                cs.Select(ContactDto.From).ToList(), os.Select(OpportunitySummaryDto.From).ToList()));
        });

        o.MapPost("", async ([FromBody] OrganizationRequest r, HttpContext http, ICrmOrganizationRepository repo,
            ICampaignRepository campaigns, CancellationToken ct) =>
        {
            if (!await AllCampaignsExist(campaigns, r.CampaignIds, ct)) return Results.BadRequest(new { error = "Campagna non trovata." });
            var cf = r.CodiceFiscale?.Trim().ToUpperInvariant();
            if (!string.IsNullOrEmpty(cf) && await repo.FindIdByCodiceFiscaleAsync(cf, null, ct) is { } dup)
                return Results.Conflict(new { error = "Codice fiscale gia' presente.", organizationId = dup });
            var org = CrmOrganization.Create(r.Name, ownerId: CurrentUser(http));
            ApplyOrganization(org, r);
            await repo.AddAsync(org, ct);
            return Results.Created($"/api/crm/organizations/{org.Id}", OrganizationDto.From(org));
        });

        o.MapPut("/{id:guid}", async (Guid id, [FromBody] OrganizationRequest r, ICrmOrganizationRepository repo,
            ICampaignRepository campaigns, CancellationToken ct) =>
        {
            var org = await repo.GetByIdAsync(id, ct);
            if (org is null) return Results.NotFound();
            if (!await AllCampaignsExist(campaigns, r.CampaignIds, ct)) return Results.BadRequest(new { error = "Campagna non trovata." });
            var cf = r.CodiceFiscale?.Trim().ToUpperInvariant();
            if (!string.IsNullOrEmpty(cf) && await repo.FindIdByCodiceFiscaleAsync(cf, id, ct) is { } dup)
                return Results.Conflict(new { error = "Codice fiscale gia' presente.", organizationId = dup });
            ApplyOrganization(org, r);
            await repo.UpdateAsync(org, ct);
            return Results.Ok(OrganizationDto.From(org));
        });

        // Importa un TeatroContact (dato grezzo dello scraper) come organizzazione "da verificare".
        o.MapPost("/import-teatro", async ([FromBody] ImportTeatroRequest r, HttpContext http,
            ITeatroContactRepository teatri, ICrmOrganizationRepository repo, ICampaignRepository campaigns,
            CancellationToken ct) =>
        {
            var name = r.TeatroName?.Trim();
            if (string.IsNullOrEmpty(name)) return Results.BadRequest(new { error = "teatroName obbligatorio." });
            var t = await teatri.GetByNameAsync(name, ct);
            if (t is null) return Results.NotFound(new { error = "TeatroContact non trovato." });
            if (!await AllCampaignsExist(campaigns, r.CampaignIds, ct)) return Results.BadRequest(new { error = "Campagna non trovata." });

            var existing = await repo.GetByTeatroContactNameAsync(t.TeatroName, ct);
            if (existing is not null)
                return Results.Conflict(new { error = "Gia' importato.", organizationId = existing.Id });

            var org = CrmOrganization.Create(t.TeatroName, region: t.Regione,
                sourceText: "Import da TeatroContact (scraper)", teatroContactName: t.TeatroName, ownerId: CurrentUser(http));
            org.ApplyImportedContact(t.Address, t.Website, t.Email, t.Phone, t.ContactPageUrl ?? t.Website);
            if (r.CampaignIds is not null) org.SetCampaigns(r.CampaignIds);
            await repo.AddAsync(org, ct);
            return Results.Created($"/api/crm/organizations/{org.Id}", OrganizationDto.From(org));
        });
    }

    // -- Referenti -------------------------------------------------------------

    private static void MapContacts(RouteGroupBuilder g)
    {
        var c = g.MapGroup("/contacts");

        c.MapGet("", async (Guid organizationId, ICrmContactRepository repo, CancellationToken ct) =>
            Results.Ok((await repo.GetByOrganizationAsync(organizationId, ct)).Select(ContactDto.From)));

        c.MapGet("/{id:guid}", async (Guid id, ICrmContactRepository repo, CancellationToken ct) =>
            await repo.GetByIdAsync(id, ct) is { } x ? Results.Ok(ContactDto.From(x)) : Results.NotFound());

        c.MapPost("", async ([FromBody] ContactRequest r, HttpContext http, ICrmContactRepository repo,
            ICrmOrganizationRepository orgs, CancellationToken ct) =>
        {
            if (!await orgs.ExistsAsync(r.OrganizationId, ct)) return Results.BadRequest(new { error = "Organizzazione non trovata." });
            var x = CrmContact.Create(r.FirstName, r.LastName, r.OrganizationId, r.Role, r.Email, r.Phone,
                r.SourceText, r.Notes, CurrentUser(http));
            await repo.AddAsync(x, ct);
            return Results.Created($"/api/crm/contacts/{x.Id}", ContactDto.From(x));
        });

        c.MapPut("/{id:guid}", async (Guid id, [FromBody] ContactRequest r, ICrmContactRepository repo,
            ICrmOrganizationRepository orgs, CancellationToken ct) =>
        {
            var x = await repo.GetByIdAsync(id, ct);
            if (x is null) return Results.NotFound();
            if (!await orgs.ExistsAsync(r.OrganizationId, ct)) return Results.BadRequest(new { error = "Organizzazione non trovata." });
            x.Update(r.FirstName, r.LastName, r.OrganizationId, r.Role, r.Email, r.Phone, r.SourceText, r.Notes);
            await repo.UpdateAsync(x, ct);
            return Results.Ok(ContactDto.From(x));
        });

        c.MapDelete("/{id:guid}", async (Guid id, ICrmContactRepository repo, CancellationToken ct) =>
        {
            var x = await repo.GetByIdAsync(id, ct);
            if (x is null) return Results.NotFound();
            await repo.DeleteAsync(x, ct);
            return Results.NoContent();
        });
    }

    // -- Opportunita' ----------------------------------------------------------

    private static async Task<OpportunityDetailDto> BuildDetail(Opportunity o, ICampaignRepository campaigns,
        ICrmOrganizationRepository orgs, ICrmContactRepository contacts, CancellationToken ct)
    {
        var camp = await campaigns.GetByIdAsync(o.CampaignId, ct);
        var org = await orgs.GetByIdAsync(o.OrganizationId, ct);
        var cs = (await contacts.GetByIdsAsync(o.Contacts.Select(x => x.ContactId), ct)).ToDictionary(x => x.Id);
        return new OpportunityDetailDto(
            OpportunityDto.From(o, camp?.Name ?? "", org?.Name ?? ""),
            o.StageChanges.OrderBy(s => s.ChangedAt).Select(StageChangeDto.From).ToList(),
            o.Contacts.Select(x => new OpportunityContactDto(x.ContactId, x.Role,
                cs.TryGetValue(x.ContactId, out var c) ? ContactDto.From(c) : null)).ToList(),
            o.Activities.OrderBy(a => a.DueAt ?? a.ActivityAt ?? a.CreatedAt).Select(ActivityDto.From).ToList());
    }

    private static async Task<string?> ValidateContacts(IReadOnlyList<OpportunityContactRequest>? list, Guid organizationId,
        ICrmContactRepository contacts, CancellationToken ct)
    {
        if (list is null) return null;
        var ids = list.Select(x => x.ContactId).Distinct().ToList();
        var found = await contacts.GetByIdsAsync(ids, ct);
        if (found.Count != ids.Count) return "Referente non trovato.";
        if (found.Any(c => c.OrganizationId != organizationId)) return "Il referente non appartiene all'organizzazione.";
        return null;
    }

    private static void MapOpportunities(RouteGroupBuilder g)
    {
        var o = g.MapGroup("/opportunities");

        // Filtri: campaignId, stage, priority, organizationId, reliability (affidabilita' dell'organizzazione).
        o.MapGet("", async (IOpportunityRepository repo, Guid? campaignId, OpportunityStage? stage,
            OpportunityPriority? priority, Guid? organizationId, string? reliability, CancellationToken ct) =>
        {
            Reliability? rel = null;
            if (!string.IsNullOrWhiteSpace(reliability))
            {
                if (!Enum.TryParse<Reliability>(reliability.Trim(), true, out var parsed) || !Enum.IsDefined(parsed))
                    return Results.BadRequest(new { error = "reliability deve essere DaVerificare, Verificato o NonAggiornato." });
                rel = parsed;
            }
            return Results.Ok((await repo.SearchAsync(new OpportunityFilter(campaignId, stage, priority, organizationId, rel), ct))
                .Select(OpportunitySummaryDto.From));
        });

        o.MapGet("/{id:guid}", async (Guid id, IOpportunityRepository repo, ICampaignRepository campaigns,
            ICrmOrganizationRepository orgs, ICrmContactRepository contacts, CancellationToken ct) =>
        {
            var x = await repo.GetDetailAsync(id, ct);
            return x is null ? Results.NotFound() : Results.Ok(await BuildDetail(x, campaigns, orgs, contacts, ct));
        });

        o.MapPost("", async ([FromBody] OpportunityRequest r, HttpContext http, IOpportunityRepository repo,
            ICampaignRepository campaigns, ICrmOrganizationRepository orgs, ICrmContactRepository contacts,
            CancellationToken ct) =>
        {
            if (await campaigns.GetByIdAsync(r.CampaignId, ct) is null) return Results.BadRequest(new { error = "Campagna non trovata." });
            if (!await orgs.ExistsAsync(r.OrganizationId, ct)) return Results.BadRequest(new { error = "Organizzazione non trovata." });
            if (await repo.FindIdForAsync(r.CampaignId, r.OrganizationId, ct) is { } existingOpp)
                return Results.Conflict(new
                {
                    error = "Esiste gia' un'opportunita' per questa organizzazione nella campagna.",
                    opportunityId = existingOpp,
                });
            if (await ValidateContacts(r.Contacts, r.OrganizationId, contacts, ct) is { } err) return Results.BadRequest(new { error = err });

            var x = Opportunity.Create(r.CampaignId, r.OrganizationId, r.Priority ?? OpportunityPriority.Media,
                r.Probability, r.ExpectedValue, r.ExpectedCosts, r.NextAction, r.NextActionDate, r.LeadSource,
                r.Notes, CurrentUser(http));
            x.Update(r.Priority ?? OpportunityPriority.Media, r.Probability, r.ExpectedValue, r.ExpectedCosts,
                r.FirstContactDate, r.LastContactDate, r.NextAction, r.NextActionDate, r.LeadSource, r.Notes);
            foreach (var c in r.Contacts ?? []) x.SetContact(c.ContactId, c.Role);
            await repo.AddAsync(x, ct);
            return Results.Created($"/api/crm/opportunities/{x.Id}", await BuildDetail(x, campaigns, orgs, contacts, ct));
        });

        // La fase NON si modifica da qui: usare POST /{id}/stage. CampaignId/OrganizationId sono immutabili.
        o.MapPut("/{id:guid}", async (Guid id, [FromBody] OpportunityRequest r, IOpportunityRepository repo,
            ICampaignRepository campaigns, ICrmOrganizationRepository orgs, ICrmContactRepository contacts,
            CancellationToken ct) =>
        {
            var x = await repo.GetDetailAsync(id, ct);
            if (x is null) return Results.NotFound();
            if (await ValidateContacts(r.Contacts, x.OrganizationId, contacts, ct) is { } err) return Results.BadRequest(new { error = err });
            x.Update(r.Priority ?? x.Priority, r.Probability, r.ExpectedValue, r.ExpectedCosts, r.FirstContactDate,
                r.LastContactDate, r.NextAction, r.NextActionDate, r.LeadSource, r.Notes);
            if (r.Contacts is not null)
            {
                var keep = r.Contacts.Select(c => c.ContactId).ToHashSet();
                foreach (var old in x.Contacts.Where(c => !keep.Contains(c.ContactId)).ToList()) x.RemoveContact(old.ContactId);
                foreach (var c in r.Contacts) x.SetContact(c.ContactId, c.Role);
            }
            await repo.SaveAsync(ct);
            return Results.Ok(await BuildDetail(x, campaigns, orgs, contacts, ct));
        });

        o.MapPost("/{id:guid}/stage", async (Guid id, [FromBody] ChangeStageRequest r, HttpContext http,
            IOpportunityRepository repo, ICampaignRepository campaigns, ICrmOrganizationRepository orgs,
            ICrmContactRepository contacts, DistributionSettingsService settings, CancellationToken ct) =>
        {
            var x = await repo.GetDetailAsync(id, ct);
            if (x is null) return Results.NotFound();
            // Il motivo di perdita deve essere uno di quelli configurati in Impostazioni > Distribuzione.
            var (reason, reasonError) = await settings.CheckLossReasonAsync(r.LossReason, ct);
            if (reasonError is not null) return Results.BadRequest(new { error = reasonError });
            x.ChangeStage(r.Stage, CurrentUser(http), r.Note, reason ?? r.LossReason);
            await repo.SaveAsync(ct);
            return Results.Ok(await BuildDetail(x, campaigns, orgs, contacts, ct));
        });

        o.MapGet("/{id:guid}/activities", async (Guid id, IOpportunityRepository repo, CancellationToken ct) =>
        {
            var x = await repo.GetDetailAsync(id, ct);
            return x is null
                ? Results.NotFound()
                : Results.Ok(x.Activities.OrderBy(a => a.DueAt ?? a.ActivityAt ?? a.CreatedAt).Select(ActivityDto.From));
        });

        o.MapPost("/{id:guid}/activities", async (Guid id, [FromBody] ActivityRequest r, HttpContext http,
            IOpportunityRepository repo, CancellationToken ct) =>
        {
            var x = await repo.GetDetailAsync(id, ct);
            if (x is null) return Results.NotFound();
            var a = x.AddActivity(r.Type, r.Title, r.ActivityAt, r.DueAt, r.Status ?? ActivityStatus.DaFare,
                r.Outcome, r.Notes, CurrentUser(http));
            await repo.SaveAsync(ct);
            return Results.Created($"/api/crm/opportunities/{id}/activities/{a.Id}", ActivityDto.From(a));
        });

        // Accetta un'attivita' suggerita dalle regole di follow-up (non e' un invio: toglie solo il flag "suggerita").
        o.MapPost("/{id:guid}/activities/{activityId:guid}/accept", async (Guid id, Guid activityId,
            IOpportunityRepository repo, CancellationToken ct) =>
        {
            var x = await repo.GetDetailAsync(id, ct);
            var a = x?.Activities.FirstOrDefault(v => v.Id == activityId);
            if (x is null || a is null) return Results.NotFound();
            x.AcceptSuggestion(activityId);
            await repo.SaveAsync(ct);
            return Results.Ok(ActivityDto.From(a));
        });

        o.MapPut("/{id:guid}/activities/{activityId:guid}",async (Guid id, Guid activityId,
            [FromBody] ActivityRequest r, IOpportunityRepository repo, CancellationToken ct) =>
        {
            var x = await repo.GetDetailAsync(id, ct);
            var a = x?.Activities.FirstOrDefault(v => v.Id == activityId);
            if (x is null || a is null) return Results.NotFound();
            x.UpdateActivity(activityId, r.Type, r.Title, r.ActivityAt, r.DueAt, r.Status ?? a.Status, r.Outcome, r.Notes);
            await repo.SaveAsync(ct);
            return Results.Ok(ActivityDto.From(a));
        });
    }

    // -- Attivita' trasversali -------------------------------------------------

    private static (DateTime? From, DateTime? To)? DueRange(string? due, DateTime nowUtc, TimeZoneInfo tz)
    {
        var today = CrmTime.StartOfLocalDayUtc(nowUtc, tz);
        return due?.ToLowerInvariant() switch
        {
            "overdue" => (null, nowUtc),                                   // scadute e non chiuse
            "today" => (today, CrmTime.StartOfLocalDayUtc(nowUtc, tz, 1)), // oggi (anche gia' trascorse nella giornata)
            "week" => (nowUtc, nowUtc.AddDays(7)),                         // prossimi 7 giorni
            _ => null,
        };
    }

    private static void MapActivities(RouteGroupBuilder g)
    {
        // due=overdue | today | week.
        g.MapGet("/activities", async (string? due, IOpportunityRepository repo, IOptions<CrmOptions> opt, CancellationToken ct) =>
        {
            var range = DueRange(due, DateTime.UtcNow, CrmTime.Resolve(opt.Value.TimeZone));
            if (range is null) return Results.BadRequest(new { error = "due deve essere 'overdue', 'today' o 'week'." });
            return Results.Ok((await repo.GetActivitiesInRangeAsync(range.Value.From, range.Value.To, ct))
                .Select(ActivityOverviewDto.From));
        });

        // "Da fare": scadute, oggi, resto della settimana (7 giorni), in una sola chiamata.
        g.MapGet("/todo", async (IOpportunityRepository repo, IOptions<CrmOptions> opt, CancellationToken ct) =>
        {
            var now = DateTime.UtcNow;
            var tz = CrmTime.Resolve(opt.Value.TimeZone);
            var todayStart = CrmTime.StartOfLocalDayUtc(now, tz);
            var tomorrow = CrmTime.StartOfLocalDayUtc(now, tz, 1);
            var weekEnd = CrmTime.StartOfLocalDayUtc(now, tz, 7);
            var overdue = await repo.GetActivitiesInRangeAsync(null, todayStart, ct);
            var today = await repo.GetActivitiesInRangeAsync(todayStart, tomorrow, ct);
            var week = await repo.GetActivitiesInRangeAsync(tomorrow, weekEnd, ct);
            return Results.Ok(new TodoDto(
                overdue.Select(ActivityOverviewDto.From).ToList(),
                today.Select(ActivityOverviewDto.From).ToList(),
                week.Select(ActivityOverviewDto.From).ToList()));
        });
    }
}
