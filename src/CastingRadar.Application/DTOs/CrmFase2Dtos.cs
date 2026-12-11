using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.DTOs;

// Contratto CRM Fase 2. Enum serializzati come stringa; date ISO 8601 UTC. Vedi docs/analysis/crm-fase2-api.md.

// -- Proposte economiche -------------------------------------------------------
public record ProposalDto(
    Guid Id, Guid OpportunityId, int Version, decimal? Amount, string Currency, ProposalStatus Status, string? Terms,
    DateTime? SentAt, DateTime? ValidUntil, string? Notes, DateTime CreatedAt, DateTime UpdatedAt)
{
    public static ProposalDto From(EconomicProposal p) => new(p.Id, p.OpportunityId, p.Version, p.Amount, p.Currency,
        p.Status, p.Terms, p.SentAt, p.ValidUntil, p.Notes, p.CreatedAt, p.UpdatedAt);
}

/// <summary>Nuova versione (la versione e' assegnata dal server) o aggiornamento. Nessun importo predefinito.</summary>
public record ProposalRequest(
    decimal? Amount, ProposalStatus? Status, string? Terms, DateTime? SentAt, DateTime? ValidUntil, string? Notes,
    string? Currency);

// -- Date e repliche -----------------------------------------------------------
public record ReplicaDto(
    Guid Id, Guid EngagementId, DateTime StartsAt, DateTime? EndsAt, string? Location, string? Notes,
    EngagementStatus Status, string? IcsUid, int? Attendance = null, decimal? Revenue = null, string? ActualsNotes = null,
    DateTime? ActualsRecordedAt = null)
{
    public static ReplicaDto From(Replica r) => new(r.Id, r.EngagementId, r.StartsAt, r.EndsAt, r.Location, r.Notes,
        r.Status, r.IcsUid, r.Attendance, r.Revenue, r.ActualsNotes, r.ActualsRecordedAt);
}

public record EngagementDto(
    Guid Id, Guid OpportunityId, string Title, string? Venue, EngagementStatus Status, string? Notes,
    IReadOnlyList<ReplicaDto> Replicas, DateTime CreatedAt, DateTime UpdatedAt)
{
    public static EngagementDto From(Engagement e) => new(e.Id, e.OpportunityId, e.Title, e.Venue, e.Status, e.Notes,
        e.Replicas.OrderBy(r => r.StartsAt).Select(ReplicaDto.From).ToList(), e.CreatedAt, e.UpdatedAt);
}

public record EngagementRequest(string Title, string? Venue, EngagementStatus? Status, string? Notes);

public record ReplicaRequest(DateTime StartsAt, DateTime? EndsAt, string? Location, string? Notes, EngagementStatus? Status);

/// <summary>Voce di calendario: kind = replica | activity.</summary>
public record CalendarEventDto(
    string Kind, string Id, string Title, DateTime Start, DateTime? End, string? Location, EngagementStatus? ReplicaStatus,
    ActivityStatus? ActivityStatus, Guid OpportunityId, Guid? EngagementId, string OrganizationName, string CampaignName);

public record IcsImportResultDto(
    Guid EngagementId, int Imported, int Duplicates, int Skipped, int Recurring, IReadOnlyList<string> Warnings);

// -- Materiali -----------------------------------------------------------------
/// <summary>File caricato su una versione. La chiave di storage non e' mai esposta.</summary>
public record MaterialFileDto(string FileName, string ContentType, long SizeBytes);

/// <summary>url = null se la versione ha solo il file; file = null se la versione ha solo il link.</summary>
public record MaterialVersionDto(Guid Id, int Number, string? Url, string? Notes, bool IsApproved, DateTime CreatedAt,
    MaterialFileDto? File)
{
    public static MaterialVersionDto From(MaterialVersion v, Guid? approvedId) =>
        new(v.Id, v.Number, v.Url.Length == 0 ? null : v.Url, v.Notes, v.Id == approvedId, v.CreatedAt, FileOf(v));

    public static MaterialFileDto? FileOf(MaterialVersion v) =>
        v.HasFile ? new MaterialFileDto(v.FileName ?? "allegato", v.ContentType ?? "application/octet-stream", v.SizeBytes ?? 0) : null;
}

/// <summary>url = link dell'ultima versione; versions in ordine decrescente di numero; approvedVersion = numero della versione approvata (null se nessuna).</summary>
public record MaterialDto(
    Guid Id, Guid? ProductionId, Guid? OpportunityId, string Title, string? Url, MaterialKind Kind, string? Notes,
    DateTime CreatedAt, DateTime UpdatedAt, MaterialVisibility Visibility, Guid? ApprovedVersionId, int? ApprovedVersion,
    DateTime? ApprovedAt, IReadOnlyList<MaterialVersionDto> Versions)
{
    public static MaterialDto From(Material m) => new(m.Id, m.ProductionId, m.OpportunityId, m.Title, m.Url.Length == 0 ? null : m.Url, m.Kind,
        m.Notes, m.CreatedAt, m.UpdatedAt, m.Visibility, m.ApprovedVersionId,
        m.Versions.FirstOrDefault(v => v.Id == m.ApprovedVersionId)?.Number, m.ApprovedAt,
        m.Versions.OrderByDescending(v => v.Number).Select(v => MaterialVersionDto.From(v, m.ApprovedVersionId)).ToList());
}

/// <summary>visibility omessa = invariata (Interno in creazione). Su PUT, url corregge il link della versione piu' recente.</summary>
public record MaterialRequest(string Title, string? Url, MaterialKind? Kind, string? Notes, MaterialVisibility? Visibility = null);

/// <summary>url facoltativo se subito dopo si carica un file sulla versione.</summary>
public record MaterialVersionRequest(string? Url, string? Notes);

// -- Email ---------------------------------------------------------------------
/// <summary>La password non e' mai restituita: solo hasPassword.</summary>
public record ImapSettingsDto(
    string Host, int Port, string Security, string Username, bool HasPassword, string Folder, string? SentFolder,
    bool Enabled, string? WebmailUrlTemplate, DateTime? LastSyncAt, string? LastError, bool SyncPending)
{
    public static ImapSettingsDto Empty() =>
        new("", 993, ImapSettings.SslOnConnect, "", false, "INBOX", null, false, null, null, null, false);

    public static ImapSettingsDto From(ImapSettings s) => new(s.Host, s.Port, s.Security, s.Username, s.HasPassword,
        s.Folder, s.SentFolder, s.Enabled, s.WebmailUrlTemplate, s.LastSyncAt, s.LastError, s.SyncRequestedAt is not null);
}

/// <summary>Password: null = invariata; "" = rimuovi; altro = nuova password (cifrata prima del salvataggio).</summary>
public record ImapSettingsRequest(
    string Host, int? Port, string? Security, string Username, string? Password, string? Folder, string? SentFolder,
    bool? Enabled, string? WebmailUrlTemplate);

public record ImapTestResultDto(bool Ok, string? Error);

public record EmailDto(
    Guid Id, string MessageId, string ThreadKey, EmailDirection Direction, string FromAddress, string? FromName,
    string ToAddresses, string Subject, DateTime SentAt, string? BodyText, Guid? OpportunityId, Guid? ContactId,
    string? LinkSource, string? WebmailUrl)
{
    public static EmailDto From(EmailMessage m, string? webmailTemplate, bool includeBody) => new(m.Id, m.MessageId,
        m.ThreadKey, m.Direction, m.FromAddress, m.FromName, m.ToAddresses, m.Subject, m.SentAt,
        includeBody ? m.BodyText : null, m.OpportunityId, m.ContactId, m.LinkSource,
        Application.Crm.WebmailLink.Build(webmailTemplate, m));
}

public record EmailLinkRequest(Guid? OpportunityId, Guid? ContactId);

public record EmailTemplateDto(Guid Id, string Name, string Subject, string Body, OpportunityStage? Stage,
    DateTime CreatedAt, DateTime UpdatedAt, IReadOnlyList<MaterialKind> AttachmentKinds)
{
    public static EmailTemplateDto From(EmailTemplate t) =>
        new(t.Id, t.Name, t.Subject, t.Body, t.Stage, t.CreatedAt, t.UpdatedAt, t.AttachmentKinds.ToList());
}

/// <summary>attachmentKinds omesso (null) in modifica = invariato.</summary>
public record EmailTemplateRequest(string Name, string? Subject, string Body, OpportunityStage? Stage,
    List<MaterialKind>? AttachmentKinds = null);

public record RenderTemplateRequest(Guid OpportunityId, Guid? ContactId);

/// <summary>Come il render; materialIds = sottoinsieme dei candidati (omesso = tutti).</summary>
public record EmlTemplateRequest(Guid OpportunityId, Guid? ContactId, List<Guid>? MaterialIds = null);

public record RenderedFileDto(string FileName, long SizeBytes);

/// <summary>Materiale candidato come allegato/link: versione approvata di un materiale condivisibile.</summary>
public record RenderedMaterialDto(Guid MaterialId, string Title, MaterialKind Kind, Guid VersionId, int VersionNumber,
    string? Url, RenderedFileDto? File);

/// <summary>Bozza da copiare. Nessun invio: il client non ha alcun endpoint per spedire.</summary>
public record EmailDraftDto(string To, string Subject, string Body, IReadOnlyList<string> MissingFields,
    IReadOnlyList<RenderedMaterialDto> Materials, IReadOnlyList<string> Warnings);

public record EmailSyncResultDto(int Imported, int Linked, string? Error);

// -- Report --------------------------------------------------------------------
public record StageCountDto(string Stage, string Kind, int Current, int Reached, decimal? ConversionFromPrevious);

public record CampaignConversionDto(
    Guid CampaignId, string CampaignName, int Total, int Open, int Won, int Lost, decimal? WinRate);

public record ConversionReportDto(IReadOnlyList<StageCountDto> Stages, IReadOnlyList<CampaignConversionDto> Campaigns);

public record StageTimeDto(string Stage, int Samples, double? AvgDays);

public record TimesReportDto(IReadOnlyList<StageTimeDto> Stages, double? AvgDaysToWin, int WinSamples,
    double? AvgDaysToFirstResponse, int ResponseSamples);

public record PipelineStageValueDto(string Stage, int Count, decimal Total, decimal Weighted, int MissingValue);

public record PipelineReportDto(
    IReadOnlyList<PipelineStageValueDto> Stages, decimal OpenTotal, decimal OpenWeighted, decimal WonTotal,
    int OpenWithoutValue, int OpenWithoutProbability);
