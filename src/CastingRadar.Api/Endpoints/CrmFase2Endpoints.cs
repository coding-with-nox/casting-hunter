using System.Security.Claims;
using System.Text;
using CastingRadar.Application.Crm;
using CastingRadar.Application.DTOs;
using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace CastingRadar.Api.Endpoints;

/// <summary>CRM Fase 2: proposte, date/repliche e calendario, materiali, email IMAP, report ed export. Tutto sotto /api/crm.</summary>
public static class CrmFase2Endpoints
{
    private static string? CurrentUser(HttpContext ctx) =>
        ctx.User.FindFirst("sub")?.Value ?? ctx.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    public static void MapCrmFase2(this RouteGroupBuilder g)
    {
        MapProposals(g);
        MapEngagements(g);
        MapCalendar(g);
        MapMaterials(g);
        MapEmail(g);
        MapReports(g);
        g.MapCalendarFeedSettings();
    }

    // -- Proposte economiche ---------------------------------------------------

    private static void MapProposals(RouteGroupBuilder g)
    {
        var p = g.MapGroup("/opportunities/{id:guid}/proposals");

        p.MapGet("", async (Guid id, IOpportunityRepository opps, IProposalRepository repo, CancellationToken ct) =>
            !await opps.ExistsAsync(id, ct) ? Results.NotFound()
                : Results.Ok((await repo.ListAsync(id, ct)).Select(ProposalDto.From)));

        // Crea una nuova versione (numero progressivo assegnato dal server). Nessun importo predefinito.
        p.MapPost("", async (Guid id, [FromBody] ProposalRequest r, HttpContext http, IOpportunityRepository opps,
            IProposalRepository repo, CancellationToken ct) =>
        {
            if (!await opps.ExistsAsync(id, ct)) return Results.NotFound();
            var x = EconomicProposal.Create(id, await repo.NextVersionAsync(id, ct), r.Amount, r.Status ?? ProposalStatus.Bozza,
                r.Terms, r.SentAt, r.ValidUntil, r.Notes, r.Currency, CurrentUser(http));
            await repo.AddAsync(x, ct);
            return Results.Created($"/api/crm/opportunities/{id}/proposals/{x.Id}", ProposalDto.From(x));
        });

        p.MapPut("/{proposalId:guid}", async (Guid id, Guid proposalId, [FromBody] ProposalRequest r,
            IProposalRepository repo, CancellationToken ct) =>
        {
            var x = await repo.GetAsync(proposalId, ct);
            if (x is null || x.OpportunityId != id) return Results.NotFound();
            x.Update(r.Amount, r.Status ?? x.Status, r.Terms, r.SentAt, r.ValidUntil, r.Notes, r.Currency);
            await repo.SaveAsync(ct);
            return Results.Ok(ProposalDto.From(x));
        });
    }

    // -- Date e repliche -------------------------------------------------------

    private static void MapEngagements(RouteGroupBuilder g)
    {
        g.MapGet("/opportunities/{id:guid}/engagements", async (Guid id, IOpportunityRepository opps,
            IEngagementRepository repo, CancellationToken ct) =>
            !await opps.ExistsAsync(id, ct) ? Results.NotFound()
                : Results.Ok((await repo.ListByOpportunityAsync(id, ct)).Select(EngagementDto.From)));

        g.MapPost("/opportunities/{id:guid}/engagements", async (Guid id, [FromBody] EngagementRequest r, HttpContext http,
            IOpportunityRepository opps, IEngagementRepository repo, CancellationToken ct) =>
        {
            if (!await opps.ExistsAsync(id, ct)) return Results.NotFound();
            var x = Engagement.Create(id, r.Title, r.Venue, r.Status ?? EngagementStatus.Ipotesi, r.Notes, CurrentUser(http));
            await repo.AddAsync(x, ct);
            return Results.Created($"/api/crm/engagements/{x.Id}", EngagementDto.From(x));
        });

        var e = g.MapGroup("/engagements");

        e.MapGet("/{id:guid}", async (Guid id, IEngagementRepository repo, CancellationToken ct) =>
            await repo.GetAsync(id, ct) is { } x ? Results.Ok(EngagementDto.From(x)) : Results.NotFound());

        e.MapPut("/{id:guid}", async (Guid id, [FromBody] EngagementRequest r, IEngagementRepository repo, CancellationToken ct) =>
        {
            var x = await repo.GetAsync(id, ct);
            if (x is null) return Results.NotFound();
            x.Update(r.Title, r.Venue, r.Status ?? x.Status, r.Notes);
            await repo.SaveAsync(ct);
            return Results.Ok(EngagementDto.From(x));
        });

        e.MapDelete("/{id:guid}", async (Guid id, IEngagementRepository repo, CancellationToken ct) =>
        {
            var x = await repo.GetAsync(id, ct);
            if (x is null) return Results.NotFound();
            await repo.DeleteAsync(x, ct);
            return Results.NoContent();
        });

        e.MapPost("/{id:guid}/replicas", async (Guid id, [FromBody] ReplicaRequest r, HttpContext http,
            IEngagementRepository repo, CancellationToken ct) =>
        {
            var x = await repo.GetAsync(id, ct);
            if (x is null) return Results.NotFound();
            var rep = x.AddReplica(r.StartsAt, r.EndsAt, r.Location, r.Notes, r.Status, null, CurrentUser(http));
            await repo.SaveAsync(ct);
            return Results.Created($"/api/crm/engagements/{id}/replicas/{rep.Id}", ReplicaDto.From(rep));
        });

        e.MapPut("/{id:guid}/replicas/{replicaId:guid}", async (Guid id, Guid replicaId, [FromBody] ReplicaRequest r,
            IEngagementRepository repo, CancellationToken ct) =>
        {
            var x = await repo.GetAsync(id, ct);
            var rep = x?.Replicas.FirstOrDefault(v => v.Id == replicaId);
            if (x is null || rep is null) return Results.NotFound();
            x.UpdateReplica(replicaId, r.StartsAt, r.EndsAt, r.Location, r.Notes, r.Status ?? rep.Status);
            await repo.SaveAsync(ct);
            return Results.Ok(ReplicaDto.From(rep));
        });

        e.MapDelete("/{id:guid}/replicas/{replicaId:guid}", async (Guid id, Guid replicaId, IEngagementRepository repo,
            CancellationToken ct) =>
        {
            var x = await repo.GetAsync(id, ct);
            if (x is null || !x.RemoveReplica(replicaId)) return Results.NotFound();
            await repo.SaveAsync(ct);
            return Results.NoContent();
        });

        // Chiusura replica: stato Svolta + consuntivo facoltativo (spettatori, incasso, note). Nessun dato di default.
        // Se tutte le repliche non annullate sono svolte, l'ingaggio passa a Svolta.
        e.MapPost("/{id:guid}/replicas/{replicaId:guid}/complete", async (Guid id, Guid replicaId,
            [FromBody] ReplicaActualsRequest? r, IEngagementRepository repo, CancellationToken ct) =>
        {
            var x = await repo.GetAsync(id, ct);
            if (x is null || x.Replicas.All(v => v.Id != replicaId)) return Results.NotFound();
            var rep = x.CompleteReplica(replicaId, r?.Attendance, r?.Revenue, r?.Notes);
            await repo.SaveAsync(ct);
            return Results.Ok(new { replica = ReplicaDto.From(rep), engagement = EngagementDto.From(x) });
        });

        // Aggiorna il consuntivo di una replica gia' svolta (PUT sostituisce i tre campi).
        e.MapPut("/{id:guid}/replicas/{replicaId:guid}/actuals", async (Guid id, Guid replicaId,
            [FromBody] ReplicaActualsRequest r, IEngagementRepository repo, CancellationToken ct) =>
        {
            var x = await repo.GetAsync(id, ct);
            if (x is null || x.Replicas.All(v => v.Id != replicaId)) return Results.NotFound();
            var rep = x.UpdateActuals(replicaId, r.Attendance, r.Revenue, r.Notes);
            await repo.SaveAsync(ct);
            return Results.Ok(ReplicaDto.From(rep));
        });

        // .ics di una singola replica
        e.MapGet("/{id:guid}/replicas/{replicaId:guid}/export.ics", async (Guid id, Guid replicaId,
            IEngagementRepository repo, CancellationToken ct) =>
        {
            var v = await repo.GetReplicaAsync(replicaId, ct);
            if (v is null || v.EngagementId != id) return Results.NotFound();
            return IcsResult(new[] { ToIcs(v) }, v.EngagementTitle, $"replica-{replicaId:N}.ics");
        });
    }

    // -- Calendario ------------------------------------------------------------

    internal static IcsEvent ToIcs(ReplicaOverview v)
    {
        var r = v.Replica;
        var desc = $"Campagna: {v.CampaignName}" + (string.IsNullOrWhiteSpace(r.Notes) ? "" : "\n" + r.Notes);
        return new IcsEvent(r.ExportUid, $"{v.EngagementTitle} - {v.OrganizationName}", r.StartsAt, r.EndsAt, false,
            r.Location ?? v.EngagementVenue, desc, r.Status == EngagementStatus.Annullata);
    }

    internal static IResult IcsResult(IEnumerable<IcsEvent> events, string name, string fileName)
    {
        var body = Ics.Write(events, name);
        return Results.File(Encoding.UTF8.GetBytes(body), "text/calendar; charset=utf-8", fileName);
    }

    internal static (DateTime From, DateTime To, string? Error) Range(DateTime? from, DateTime? to, int defaultBackDays, int defaultSpanDays)
    {
        var f = from is null ? DateTime.UtcNow.Date.AddDays(-defaultBackDays) : DateTime.SpecifyKind(from.Value.ToUniversalTime(), DateTimeKind.Utc);
        var t = to is null ? f.AddDays(defaultSpanDays) : DateTime.SpecifyKind(to.Value.ToUniversalTime(), DateTimeKind.Utc);
        if (t <= f) return (f, t, "L'intervallo non e' valido: 'to' deve seguire 'from'.");
        if ((t - f).TotalDays > 800) return (f, t, "Intervallo troppo ampio (massimo 800 giorni).");
        return (f, t, null);
    }

    private static void MapCalendar(RouteGroupBuilder g)
    {
        var c = g.MapGroup("/calendar");

        // GET /calendar?from&to&activities=true : repliche (non annullate) e scadenze attivita' aperte nell'intervallo.
        c.MapGet("", async (DateTime? from, DateTime? to, bool? activities, IEngagementRepository repo,
            IOpportunityRepository opps, CancellationToken ct) =>
        {
            var (f, t, err) = Range(from, to, 0, 31);
            if (err is not null) return Results.BadRequest(new { error = err });
            var events = (await repo.GetReplicasInRangeAsync(f, t, true, ct)).Select(v => new CalendarEventDto(
                "replica", v.Replica.Id.ToString(), $"{v.EngagementTitle} - {v.OrganizationName}", v.Replica.StartsAt,
                v.Replica.EndsAt, v.Replica.Location ?? v.EngagementVenue, v.Replica.Status, null, v.OpportunityId,
                v.EngagementId, v.OrganizationName, v.CampaignName)).ToList();
            if (activities ?? true)
            {
                events.AddRange((await opps.GetActivitiesInRangeAsync(f, t, ct)).Select(a => new CalendarEventDto(
                    "activity", a.Activity.Id.ToString(), a.Activity.Title, a.Activity.DueAt!.Value, null, null, null,
                    a.Activity.Status, a.Activity.OpportunityId, null, a.OrganizationName, a.CampaignName)));
            }
            return Results.Ok(events.OrderBy(x => x.Start).ToList());
        });

        // Feed .ics di tutte le repliche (annullate incluse con STATUS:CANCELLED).
        c.MapGet("/export.ics", async (DateTime? from, DateTime? to, IEngagementRepository repo, CancellationToken ct) =>
        {
            var (f, t, err) = Range(from, to, 30, 400);
            if (err is not null) return Results.BadRequest(new { error = err });
            var list = await repo.GetReplicasInRangeAsync(f, t, true, ct);
            return IcsResult(list.Select(ToIcs), "CastingRadar", "castingradar.ics");
        });

        // Import .ics (multipart/form-data, campo "file"). Dedup su UID. Query: opportunityId (obbligatorio se manca
        // engagementId), engagementId (facoltativo), title (titolo dell'ingaggio creato).
        c.MapPost("/import", async (HttpRequest req, Guid? opportunityId, Guid? engagementId, string? title, HttpContext http,
            IOpportunityRepository opps, IEngagementRepository repo, IOptions<CrmOptions> opt, CancellationToken ct) =>
        {
            if (!req.HasFormContentType) return Results.BadRequest(new { error = "Atteso multipart/form-data con il campo 'file'." });
            var form = await req.ReadFormAsync(ct);
            var file = form.Files["file"] ?? form.Files.FirstOrDefault();
            if (file is null || file.Length == 0) return Results.BadRequest(new { error = "File .ics mancante o vuoto." });
            if (file.Length > 2 * 1024 * 1024) return Results.BadRequest(new { error = "File troppo grande (massimo 2 MB)." });

            Engagement? eng = null;
            if (engagementId is { } eid)
            {
                eng = await repo.GetAsync(eid, ct);
                if (eng is null) return Results.NotFound(new { error = "Ingaggio non trovato." });
            }
            else
            {
                if (opportunityId is not { } oid) return Results.BadRequest(new { error = "opportunityId o engagementId obbligatorio." });
                if (!await opps.ExistsAsync(oid, ct)) return Results.NotFound(new { error = "Opportunita' non trovata." });
                var wanted = string.IsNullOrWhiteSpace(title) ? "Date importate da calendario" : title.Trim();
                eng = (await repo.ListByOpportunityAsync(oid, ct)).FirstOrDefault(x => x.Title == wanted) is { } found
                    ? await repo.GetAsync(found.Id, ct)
                    : null;
                if (eng is null)
                {
                    eng = Engagement.Create(oid, wanted, null, EngagementStatus.Ipotesi, null, CurrentUser(http));
                    await repo.AddAsync(eng, ct);
                }
            }

            string text;
            using (var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8)) text = await reader.ReadToEndAsync(ct);
            var events = Ics.Parse(text, CrmTime.Resolve(opt.Value.TimeZone), out var skipped);
            var existing = await repo.GetExistingIcsUidsAsync(events.Select(e => e.Uid), ct);
            var seen = new HashSet<string>(existing);
            int imported = 0, dup = 0, recurring = 0;
            var warnings = new List<string>();
            foreach (var ev in events)
            {
                if (!seen.Add(ev.Uid)) { dup++; continue; }
                if (ev.IsRecurring) recurring++;
                eng.AddReplica(ev.StartUtc, ev.EndUtc, ev.Location, ev.Summary, ev.Cancelled ? EngagementStatus.Annullata : null,
                    ev.Uid, CurrentUser(http));
                imported++;
            }
            if (recurring > 0) warnings.Add($"{recurring} evento/i ricorrenti: importata solo la prima occorrenza.");
            if (skipped > 0) warnings.Add($"{skipped} evento/i ignorati (UID o data di inizio mancanti o non valide).");
            await repo.SaveAsync(ct);
            return Results.Ok(new IcsImportResultDto(eng.Id, imported, dup, skipped, recurring, warnings));
        }).DisableAntiforgery();
    }

    // -- Materiali -------------------------------------------------------------

    private static IResult FilterMaterials(IReadOnlyList<Material> list, string? visibility, bool? approved)
    {
        IEnumerable<Material> q = list;
        if (!string.IsNullOrWhiteSpace(visibility))
        {
            if (!Enum.TryParse<MaterialVisibility>(visibility.Trim(), true, out var v) || !Enum.IsDefined(v))
                return Results.BadRequest(new { error = "visibility deve essere Interno o Condivisibile." });
            q = q.Where(m => m.Visibility == v);
        }
        if (approved == true) q = q.Where(m => m.ApprovedVersionId is not null);
        return Results.Ok(q.Select(MaterialDto.From).ToList());
    }

    private static void MapMaterials(RouteGroupBuilder g)
    {
        // Filtri facoltativi: visibility=Interno|Condivisibile, approved=true (solo con una versione approvata).
        g.MapGet("/productions/{id:guid}/materials", async (Guid id, string? visibility, bool? approved,
            IProductionRepository prods, IMaterialRepository repo, CancellationToken ct) =>
        {
            if (await prods.GetByIdAsync(id, ct) is null) return Results.NotFound();
            return FilterMaterials(await repo.ListAsync(id, null, ct), visibility, approved);
        });

        g.MapPost("/productions/{id:guid}/materials", async (Guid id, [FromBody] MaterialRequest r, HttpContext http,
            IProductionRepository prods, IMaterialRepository repo, CancellationToken ct) =>
        {
            if (await prods.GetByIdAsync(id, ct) is null) return Results.NotFound();
            var m = Material.Create(id, null, r.Title, r.Url, r.Kind ?? MaterialKind.Altro, r.Notes, CurrentUser(http),
                r.Visibility ?? MaterialVisibility.Interno);
            await repo.AddAsync(m, ct);
            return Results.Created($"/api/crm/materials/{m.Id}", MaterialDto.From(m));
        });

        g.MapGet("/opportunities/{id:guid}/materials", async (Guid id, string? visibility, bool? approved,
            IOpportunityRepository opps, IMaterialRepository repo, CancellationToken ct) =>
        {
            if (!await opps.ExistsAsync(id, ct)) return Results.NotFound();
            return FilterMaterials(await repo.ListAsync(null, id, ct), visibility, approved);
        });

        g.MapPost("/opportunities/{id:guid}/materials", async (Guid id, [FromBody] MaterialRequest r, HttpContext http,
            IOpportunityRepository opps, IMaterialRepository repo, CancellationToken ct) =>
        {
            if (!await opps.ExistsAsync(id, ct)) return Results.NotFound();
            var m = Material.Create(null, id, r.Title, r.Url, r.Kind ?? MaterialKind.Altro, r.Notes, CurrentUser(http),
                r.Visibility ?? MaterialVisibility.Interno);
            await repo.AddAsync(m, ct);
            return Results.Created($"/api/crm/materials/{m.Id}", MaterialDto.From(m));
        });

        g.MapPut("/materials/{id:guid}", async (Guid id, [FromBody] MaterialRequest r, IMaterialRepository repo, CancellationToken ct) =>
        {
            var m = await repo.GetAsync(id, ct);
            if (m is null) return Results.NotFound();
            m.Update(r.Title, r.Url, r.Kind ?? m.Kind, r.Notes, r.Visibility);
            await repo.SaveAsync(ct);
            return Results.Ok(MaterialDto.From(m));
        });

        // Versioni: numero progressivo assegnato dal server, link proprio per versione.
        g.MapPost("/materials/{id:guid}/versions", async (Guid id, [FromBody] MaterialVersionRequest r, HttpContext http,
            IMaterialRepository repo, CancellationToken ct) =>
        {
            var m = await repo.GetAsync(id, ct);
            if (m is null) return Results.NotFound();
            var v = m.AddVersion(r.Url, r.Notes, CurrentUser(http));
            await repo.SaveAsync(ct);
            return Results.Created($"/api/crm/materials/{id}", MaterialDto.From(m));
        });

        g.MapPost("/materials/{id:guid}/versions/{versionId:guid}/approve", async (Guid id, Guid versionId,
            IMaterialRepository repo, CancellationToken ct) =>
        {
            var m = await repo.GetAsync(id, ct);
            if (m is null || m.Versions.All(v => v.Id != versionId)) return Results.NotFound();
            m.ApproveVersion(versionId);
            await repo.SaveAsync(ct);
            return Results.Ok(MaterialDto.From(m));
        });

        g.MapDelete("/materials/{id:guid}/approval", async (Guid id, IMaterialRepository repo, CancellationToken ct) =>
        {
            var m = await repo.GetAsync(id, ct);
            if (m is null) return Results.NotFound();
            m.ClearApproval();
            await repo.SaveAsync(ct);
            return Results.Ok(MaterialDto.From(m));
        });

        g.MapDelete("/materials/{id:guid}/versions/{versionId:guid}", async (Guid id, Guid versionId,
            IMaterialRepository repo, IFileStorage storage, CancellationToken ct) =>
        {
            var m = await repo.GetAsync(id, ct);
            var key = m?.FindVersion(versionId)?.StorageKey;
            if (m is null || !m.RemoveVersion(versionId)) return Results.NotFound();
            await repo.SaveAsync(ct);
            await storage.DeleteAsync(key, ct);
            return Results.Ok(MaterialDto.From(m));
        });

        g.MapDelete("/materials/{id:guid}", async (Guid id, IMaterialRepository repo, IFileStorage storage, CancellationToken ct) =>
        {
            var m = await repo.GetAsync(id, ct);
            if (m is null) return Results.NotFound();
            var keys = m.Versions.Select(v => v.StorageKey).Where(k => k is not null).ToList();
            await repo.DeleteAsync(m, ct);
            foreach (var k in keys) await storage.DeleteAsync(k, ct);
            return Results.NoContent();
        });

        // File di una versione (PDF, PNG, JPEG, WEBP, DOCX; max 15 MB). Il contenuto non viene mai eseguito ne' interpretato.
        g.MapPut("/materials/{id:guid}/versions/{versionId:guid}/file", async (Guid id, Guid versionId, HttpRequest req,
            IMaterialRepository repo, IFileStorage storage, CancellationToken ct) =>
        {
            var m = await repo.GetAsync(id, ct);
            if (m?.FindVersion(versionId) is not { } ver) return Results.NotFound();
            if (!req.HasFormContentType) return Results.BadRequest(new { error = "Atteso multipart/form-data con il campo 'file'." });
            // Limite specifico per questo endpoint (oltre al controllo sul file): 15 MB + overhead multipart.
            if (req.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
                limit.MaxRequestBodySize = AttachmentRules.MaxFileBytes + 1024 * 1024;
            IFormCollection form;
            try { form = await req.ReadFormAsync(ct); }
            catch (Exception ex) when (ex is BadHttpRequestException or InvalidDataException or IOException)
            {
                return Results.BadRequest(new { error = "File troppo grande o richiesta non valida (massimo 15 MB)." });
            }
            var file = form.Files["file"];
            if (file is null) return Results.BadRequest(new { error = "Campo 'file' mancante." });
            if (file.Length > AttachmentRules.MaxFileBytes)
                return Results.BadRequest(new { error = "File troppo grande (massimo 15 MB)." });
            byte[] bytes;
            await using (var input = file.OpenReadStream())
            {
                using var ms = new MemoryStream();
                await input.CopyToAsync(ms, ct);
                bytes = ms.ToArray();
            }
            var canonical = AttachmentRules.Validate(file.FileName, file.ContentType, bytes, out var error);
            if (canonical is null) return Results.BadRequest(new { error });
            string key;
            using (var content = new MemoryStream(bytes)) key = await storage.SaveAsync(content, ct);
            string? old;
            try
            {
                old = m.AttachFile(versionId, AttachmentRules.SanitizeFileName(file.FileName), canonical, bytes.LongLength, key);
                await repo.SaveAsync(ct);
            }
            catch
            {
                await storage.DeleteAsync(key, CancellationToken.None);
                throw;
            }
            await storage.DeleteAsync(old, ct);
            return Results.Ok(MaterialVersionDto.From(ver, m.ApprovedVersionId));
        }).DisableAntiforgery();

        g.MapDelete("/materials/{id:guid}/versions/{versionId:guid}/file", async (Guid id, Guid versionId,
            IMaterialRepository repo, IFileStorage storage, CancellationToken ct) =>
        {
            var m = await repo.GetAsync(id, ct);
            if (m?.FindVersion(versionId) is null) return Results.NotFound();
            var old = m.DetachFile(versionId);
            await repo.SaveAsync(ct);
            await storage.DeleteAsync(old, ct);
            return Results.NoContent();
        });

        g.MapGet("/materials/{id:guid}/versions/{versionId:guid}/file", async (Guid id, Guid versionId, HttpContext http,
            IMaterialRepository repo, IFileStorage storage, CancellationToken ct) =>
        {
            var m = await repo.GetAsync(id, ct);
            var ver = m?.FindVersion(versionId);
            if (ver is null || !ver.HasFile) return Results.NotFound();
            var stream = await storage.OpenReadAsync(ver.StorageKey!, ct);
            if (stream is null) return Results.NotFound();
            http.Response.Headers["X-Content-Type-Options"] = "nosniff";
            return Results.File(stream, ver.ContentType ?? "application/octet-stream",
                AttachmentRules.SanitizeFileName(ver.FileName));
        });
    }

    // -- Email -----------------------------------------------------------------

    private const string ImapRejected = "Server o porta IMAP non consentiti (porte 143/993, solo host pubblici).";

    private static void MapEmail(RouteGroupBuilder g)
    {
        var s = g.MapGroup("/settings/imap");

        s.MapGet("", async (IEmailRepository repo, CancellationToken ct) =>
            Results.Ok(await repo.GetSettingsAsync(ct) is { } x ? ImapSettingsDto.From(x) : ImapSettingsDto.Empty()));

        s.MapPut("", async ([FromBody] ImapSettingsRequest r, HttpContext http, IEmailRepository repo,
            IPasswordProtector protector, IImapHostGuard guard, CancellationToken ct) =>
        {
            if (!await guard.IsAllowedAsync(r.Host ?? "", r.Port ?? 993, ct))
                return Results.BadRequest(new { error = ImapRejected });
            var settings = await repo.GetSettingsAsync(ct);
            var isNew = settings is null;
            // Cambiare server o utente senza reinserire la password riusherebbe le credenziali salvate verso un altro host.
            if (settings is not null && r.Password is null
                && (!string.Equals(settings.Host, (r.Host ?? "").Trim(), StringComparison.OrdinalIgnoreCase)
                    || settings.Port != (r.Port ?? 993)
                    || !string.Equals(settings.Username, (r.Username ?? "").Trim(), StringComparison.OrdinalIgnoreCase)))
                return Results.Json(new
                {
                    errors = new Dictionary<string, string[]>
                    {
                        ["password"] = ["Reinserisci la password quando cambi server o utente"],
                    },
                }, statusCode: StatusCodes.Status422UnprocessableEntity);
            settings ??= ImapSettings.CreateEmpty(CurrentUser(http));
            // La password e' cifrata qui e non viene mai restituita ne' registrata nei log.
            var protectedPwd = r.Password is null ? null : r.Password.Length == 0 ? "" : protector.Protect(r.Password);
            settings.Update(r.Host, r.Port ?? 993, r.Security ?? ImapSettings.SslOnConnect, r.Username, r.Folder ?? "INBOX",
                r.SentFolder, r.Enabled ?? false, r.WebmailUrlTemplate, protectedPwd);
            if (isNew) await repo.AddSettingsAsync(settings, ct); else await repo.SaveAsync(ct);
            return Results.Ok(ImapSettingsDto.From(settings));
        });

        // Prova connessione e credenziali (TLS validato). Se la password manca nel body si usa quella salvata.
        s.MapPost("/test", async ([FromBody] ImapSettingsRequest r, IEmailRepository repo, IPasswordProtector protector,
            IMailboxReader reader, IImapHostGuard guard, ILoggerFactory logs, CancellationToken ct) =>
        {
            var saved = await repo.GetSettingsAsync(ct);
            string host, username, security;
            int port;
            string? password;
            if (!string.IsNullOrEmpty(r.Password))
            {
                host = r.Host ?? ""; port = r.Port ?? 993; username = r.Username ?? "";
                security = r.Security ?? ImapSettings.SslOnConnect;
                password = r.Password;
            }
            else
            {
                // Senza password nel body si usano SOLO i parametri salvati: la password salvata non raggiunge mai un host diverso.
                if (saved?.ProtectedPassword is not { } p) return Results.Ok(new ImapTestResultDto(false, "Password mancante."));
                host = saved.Host; port = saved.Port; username = saved.Username; security = saved.Security;
                password = protector.Unprotect(p);
            }
            if (string.IsNullOrEmpty(password)) return Results.Ok(new ImapTestResultDto(false, "Password mancante."));
            if (security is not (ImapSettings.SslOnConnect or ImapSettings.StartTls))
                return Results.Ok(new ImapTestResultDto(false, "Sicurezza non valida."));
            if (!await guard.IsAllowedAsync(host, port, ct)) return Results.Ok(new ImapTestResultDto(false, ImapRejected));
            try
            {
                await reader.TestAsync(new ImapConnectionInfo(host, port, security, username, password),
                    r.Folder ?? saved?.Folder ?? "INBOX", ct);
                return Results.Ok(new ImapTestResultDto(true, null));
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                // Dettaglio solo nel log (mai la password); al client un messaggio generico.
                logs.CreateLogger("CrmImapTest").LogWarning(ex, "Test IMAP fallito per {Host}:{Port}", host, port);
                return Results.Ok(new ImapTestResultDto(false, "Connessione o credenziali non valide."));
            }
        });

        // Chiede al Worker una sincronizzazione al prossimo giro (la sync vera e' nel Worker, in sola lettura).
        g.MapPost("/emails/sync", async (IEmailRepository repo, CancellationToken ct) =>
        {
            var settings = await repo.GetSettingsAsync(ct);
            if (settings is null || !settings.Enabled) return Results.BadRequest(new { error = "IMAP non configurato o disattivato." });
            settings.RequestSync();
            await repo.SaveAsync(ct);
            return Results.Accepted(value: ImapSettingsDto.From(settings));
        });

        // Filtri: opportunityId, contactId, unlinked, q, page, pageSize. Senza corpo (usare GET /emails/{id}).
        g.MapGet("/emails", async (Guid? opportunityId, Guid? contactId, bool? unlinked, string? q, int? page, int? pageSize,
            IEmailRepository repo, CancellationToken ct) =>
        {
            var tpl = (await repo.GetSettingsAsync(ct))?.WebmailUrlTemplate;
            var res = await repo.SearchAsync(new EmailFilter(opportunityId, contactId, unlinked, q, page ?? 1, pageSize ?? 25), ct);
            return Results.Ok(new PagedResult<EmailDto>(res.Items.Select(m => EmailDto.From(m, tpl, false)).ToList(),
                res.Total, res.Page, res.PageSize));
        });

        g.MapGet("/emails/{id:guid}", async (Guid id, IEmailRepository repo, CancellationToken ct) =>
        {
            var m = await repo.GetMessageAsync(id, ct);
            return m is null ? Results.NotFound()
                : Results.Ok(EmailDto.From(m, (await repo.GetSettingsAsync(ct))?.WebmailUrlTemplate, true));
        });

        g.MapPut("/emails/{id:guid}/link", async (Guid id, [FromBody] EmailLinkRequest r, IEmailRepository repo,
            IOpportunityRepository opps, ICrmContactRepository contacts, CancellationToken ct) =>
        {
            var m = await repo.GetMessageAsync(id, ct);
            if (m is null) return Results.NotFound();
            if (r.OpportunityId is { } o && !await opps.ExistsAsync(o, ct)) return Results.BadRequest(new { error = "Opportunita' non trovata." });
            if (r.ContactId is { } c && await contacts.GetByIdAsync(c, ct) is null) return Results.BadRequest(new { error = "Referente non trovato." });
            m.Link(r.OpportunityId, r.ContactId, "Manual");
            await repo.SaveAsync(ct);
            return Results.Ok(EmailDto.From(m, (await repo.GetSettingsAsync(ct))?.WebmailUrlTemplate, true));
        });

        // Modelli email: solo bozze da copiare, nessun invio.
        var t = g.MapGroup("/email-templates");

        t.MapGet("", async (IEmailRepository repo, CancellationToken ct) =>
            Results.Ok((await repo.ListTemplatesAsync(ct)).Select(EmailTemplateDto.From)));

        t.MapPost("", async ([FromBody] EmailTemplateRequest r, HttpContext http, IEmailRepository repo, CancellationToken ct) =>
        {
            var x = EmailTemplate.Create(r.Name, r.Subject ?? "", r.Body, r.Stage, CurrentUser(http), r.AttachmentKinds);
            await repo.AddTemplateAsync(x, ct);
            return Results.Created($"/api/crm/email-templates/{x.Id}", EmailTemplateDto.From(x));
        });

        t.MapPut("/{id:guid}", async (Guid id, [FromBody] EmailTemplateRequest r, IEmailRepository repo, CancellationToken ct) =>
        {
            var x = await repo.GetTemplateAsync(id, ct);
            if (x is null) return Results.NotFound();
            x.Update(r.Name, r.Subject ?? "", r.Body, r.Stage, r.AttachmentKinds);
            await repo.SaveAsync(ct);
            return Results.Ok(EmailTemplateDto.From(x));
        });

        t.MapDelete("/{id:guid}", async (Guid id, IEmailRepository repo, CancellationToken ct) =>
        {
            var x = await repo.GetTemplateAsync(id, ct);
            if (x is null) return Results.NotFound();
            await repo.DeleteTemplateAsync(x, ct);
            return Results.NoContent();
        });

        // Segnaposto: {organizzazione} {campagna} {produzione} {referente} {nome} {{materiali}}. Risultato = bozza (to, subject, body,
        // materials, warnings). Nessun invio.
        t.MapPost("/{id:guid}/render", async (Guid id, [FromBody] RenderTemplateRequest r, IEmailRepository repo,
            IOpportunityRepository opps, ICampaignRepository campaigns, IProductionRepository prods,
            ICrmOrganizationRepository orgs, ICrmContactRepository contacts, IMaterialRepository materials,
            CancellationToken ct) =>
        {
            var tpl = await repo.GetTemplateAsync(id, ct);
            if (tpl is null) return Results.NotFound();
            var bundle = await BuildDraftAsync(tpl, r.OpportunityId, r.ContactId, null, opps, campaigns, prods, orgs, contacts,
                materials, ct);
            return bundle is null ? Results.NotFound(new { error = "Opportunita' non trovata." }) : Results.Ok(bundle.Draft);
        });

        // Bozza .eml (message/rfc822, X-Unsent: 1) con gli allegati dei materiali scelti (materialIds omesso = tutti i candidati).
        t.MapPost("/{id:guid}/eml", async (Guid id, [FromBody] EmlTemplateRequest r, IEmailRepository repo,
            IOpportunityRepository opps, ICampaignRepository campaigns, IProductionRepository prods,
            ICrmOrganizationRepository orgs, ICrmContactRepository contacts, IMaterialRepository materials,
            IFileStorage storage, IEmlBuilder eml, CancellationToken ct) =>
        {
            var tpl = await repo.GetTemplateAsync(id, ct);
            if (tpl is null) return Results.NotFound();
            var only = r.MaterialIds?.ToHashSet();
            var bundle = await BuildDraftAsync(tpl, r.OpportunityId, r.ContactId, only, opps, campaigns, prods, orgs, contacts,
                materials, ct);
            if (bundle is null) return Results.NotFound(new { error = "Opportunita' non trovata." });
            if (only is not null && only.Except(bundle.All.Select(c => c.Material.Id)).Any())
                return Results.BadRequest(new { error = "materialIds contiene materiali non allegabili a questo modello." });

            var withFiles = bundle.Candidates.Where(c => c.Version.HasFile).ToList();
            var total = withFiles.Sum(c => c.Version.SizeBytes ?? 0);
            if (total > AttachmentRules.MaxEmlAttachmentsBytes)
                return Results.Json(new { error = "Gli allegati superano 20 MB in totale: deseleziona qualche materiale." },
                    statusCode: StatusCodes.Status422UnprocessableEntity);

            var attachments = new List<EmlAttachment>();
            foreach (var c in withFiles)
            {
                await using var stream = await storage.OpenReadAsync(c.Version.StorageKey!, ct);
                if (stream is null)
                {
                    return Results.Json(new { error = $"File di «{c.Material.Title}» non disponibile nello storage." },
                        statusCode: StatusCodes.Status422UnprocessableEntity);
                }
                using var ms = new MemoryStream();
                await stream.CopyToAsync(ms, ct);
                attachments.Add(new EmlAttachment(AttachmentRules.SanitizeFileName(c.Version.FileName),
                    c.Version.ContentType ?? "application/octet-stream", ms.ToArray()));
            }
            // Mittente solo se configurato: l'utente IMAP e' usato solo se e' un indirizzo email.
            var username = (await repo.GetSettingsAsync(ct))?.Username;
            var from = username is not null && username.Contains('@') ? username : null;
            var d = bundle.Draft;
            var bytes = eml.Build(new EmlDraft(from, string.IsNullOrWhiteSpace(d.To) ? null : d.To, d.Subject, d.Body, attachments));
            return Results.File(bytes, "message/rfc822", "bozza.eml");
        });
    }

    private sealed record DraftBundle(EmailDraftDto Draft, List<MaterialCandidates.Candidate> Candidates,
        List<MaterialCandidates.Candidate> All);

    /// <summary>Compila il modello e individua i materiali allegabili (produzione + opportunita', condivisibili, versione approvata).</summary>
    private static async Task<DraftBundle?> BuildDraftAsync(EmailTemplate tpl, Guid opportunityId, Guid? contactId,
        HashSet<Guid>? only, IOpportunityRepository opps, ICampaignRepository campaigns, IProductionRepository prods,
        ICrmOrganizationRepository orgs, ICrmContactRepository contacts, IMaterialRepository materials, CancellationToken ct)
    {
        var opp = await opps.GetDetailAsync(opportunityId, ct);
        if (opp is null) return null;
        var camp = await campaigns.GetByIdAsync(opp.CampaignId, ct);
        var org = await orgs.GetByIdAsync(opp.OrganizationId, ct);
        var prod = camp is null ? null : await prods.GetByIdAsync(camp.ProductionId, ct);
        CrmContact? contact = null;
        var cid = contactId ?? opp.Contacts.FirstOrDefault()?.ContactId;
        if (cid is { } c) contact = await contacts.GetByIdAsync(c, ct);

        var warnings = new List<string>();
        var candidates = new List<MaterialCandidates.Candidate>();
        if (tpl.AttachmentKinds.Count > 0)
        {
            var all = new List<Material>();
            if (prod is not null) all.AddRange(await materials.ListAsync(prod.Id, null, ct));
            all.AddRange(await materials.ListAsync(null, opp.Id, ct));
            candidates = MaterialCandidates.Select(all, tpl.AttachmentKinds, warnings);
        }
        var chosen = only is null ? candidates : candidates.Where(x => only.Contains(x.Material.Id)).ToList();
        var dto = EmailTemplateRenderer.Render(tpl, org?.Name ?? "", camp?.Name ?? "", prod?.Title, contact,
            chosen.Select(MaterialCandidates.ToDto).ToList(), warnings);
        // Il render espone sempre tutti i candidati; il corpo usa solo quelli scelti.
        if (only is not null) dto = dto with { Materials = candidates.Select(MaterialCandidates.ToDto).ToList() };
        return new DraftBundle(dto, chosen, candidates);
    }

    // -- Report ed export ------------------------------------------------------

    private static IResult CsvResult(string csv, string fileName) =>
        Results.File(new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray(),
            "text/csv; charset=utf-8", fileName);

    private static void MapReports(RouteGroupBuilder g)
    {
        var r = g.MapGroup("/reports");

        // from/to filtrano per data di creazione dell'opportunita'.
        r.MapGet("/conversion", async (Guid? campaignId, DateTime? from, DateTime? to, CrmReportService svc,
            IOptions<CrmOptions> opt, CancellationToken ct) =>
            Results.Ok(await svc.ConversionAsync(opt.Value, campaignId, from?.ToUniversalTime(), to?.ToUniversalTime(), ct)));

        r.MapGet("/times", async (Guid? campaignId, DateTime? from, DateTime? to, CrmReportService svc,
            IOptions<CrmOptions> opt, TimeProvider clock, CancellationToken ct) =>
            Results.Ok(await svc.TimesAsync(opt.Value, campaignId, from?.ToUniversalTime(), to?.ToUniversalTime(),
                clock.GetUtcNow().UtcDateTime, ct)));

        r.MapGet("/pipeline", async (Guid? campaignId, CrmReportService svc, IOptions<CrmOptions> opt, CancellationToken ct) =>
            Results.Ok(await svc.PipelineAsync(opt.Value, campaignId, ct)));

        var x = g.MapGroup("/export");
        x.MapGet("/opportunities.csv", async (CrmReportService svc, ICrmOrganizationRepository orgs, IOptions<CrmOptions> opt,
            CancellationToken ct) => CsvResult(await svc.OpportunitiesCsvAsync(opt.Value, orgs, ct), "opportunita.csv"));
        x.MapGet("/organizations.csv", async (CrmReportService svc, ICrmOrganizationRepository orgs, CancellationToken ct) =>
            CsvResult(await svc.OrganizationsCsvAsync(orgs, ct), "organizzazioni.csv"));
        x.MapGet("/contacts.csv", async (CrmReportService svc, ICrmContactRepository contacts, ICrmOrganizationRepository orgs,
            CancellationToken ct) => CsvResult(await svc.ContactsCsvAsync(contacts, orgs, ct), "referenti.csv"));
    }
}
