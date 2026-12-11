using System.Text;
using CastingRadar.Application.DTOs;
using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CastingRadar.Application.Crm;

/// <summary>Parametri di connessione IMAP. La password non compare mai in ToString (log).</summary>
public sealed class ImapConnectionInfo(string host, int port, string security, string username, string password)
{
    public string Host { get; } = host;
    public int Port { get; } = port;
    public string Security { get; } = security;
    public string Username { get; } = username;
    public string Password { get; } = password;
    public override string ToString() => $"{Username}@{Host}:{Port} ({Security})";
}

public record RawEmail(
    string MessageId, string? InReplyTo, IReadOnlyList<string> References, long Uid, string FromAddress, string? FromName,
    IReadOnlyList<string> To, string? Subject, DateTime DateUtc, string? BodyText);

/// <summary>Guardia SSRF per host/porta IMAP (porte 143/993, solo indirizzi pubblici).</summary>
public interface IImapHostGuard
{
    Task<bool> IsAllowedAsync(string host, int port, CancellationToken ct);
}

/// <summary>Accesso IMAP in sola lettura (nessun invio, nessuna modifica della casella). Validazione TLS sempre attiva.</summary>
public interface IMailboxReader
{
    /// <summary>Messaggi della cartella con data &gt;= sinceUtc, esclusi i Message-Id gia' noti; al massimo <paramref name="max"/> (i piu' recenti).</summary>
    Task<IReadOnlyList<RawEmail>> FetchAsync(ImapConnectionInfo info, string folder, DateTime sinceUtc, int max,
        ISet<string> knownMessageIds, CancellationToken ct);

    /// <summary>Verifica connessione e credenziali; lancia un'eccezione con messaggio leggibile se fallisce.</summary>
    Task TestAsync(ImapConnectionInfo info, string folder, CancellationToken ct);
}

/// <summary>Cifratura della password IMAP (ASP.NET Data Protection).</summary>
public interface IPasswordProtector
{
    string Protect(string plainText);
    /// <summary>Null se il valore non e' decifrabile (chiavi cambiate): l'utente deve reinserire la password.</summary>
    string? Unprotect(string protectedValue);
}

public static class WebmailLink
{
    /// <summary>Sostituisce {messageId}, {subject}, {from}, {uid} (URL-encoded) nel modello configurato.</summary>
    public static string? Build(string? template, EmailMessage m)
    {
        if (string.IsNullOrWhiteSpace(template)) return null;
        return template
            .Replace("{messageId}", Uri.EscapeDataString(m.MessageId), StringComparison.OrdinalIgnoreCase)
            .Replace("{subject}", Uri.EscapeDataString(m.Subject), StringComparison.OrdinalIgnoreCase)
            .Replace("{from}", Uri.EscapeDataString(m.FromAddress), StringComparison.OrdinalIgnoreCase)
            .Replace("{uid}", m.ImapUid.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>Collega i messaggi a opportunita' e referente tramite thread e indirizzo.</summary>
public class EmailLinker(IEmailRepository emails, ICrmContactRepository contacts, ICrmOrganizationRepository orgs,
    IOpportunityRepository opps)
{
    public record Link(Guid? OpportunityId, Guid? ContactId, string Source);

    public async Task<Link?> FindAsync(EmailMessage m, IReadOnlyList<string> references, string counterpartList, CancellationToken ct)
    {
        // 1) Thread: un messaggio dello stesso thread gia' collegato
        var keys = references.Append(m.ThreadKey).Concat(m.InReplyTo is null ? [] : [m.InReplyTo]).ToList();
        var thread = await emails.FindThreadAsync(keys, ct);
        var linked = thread.Where(t => t.OpportunityId is not null).OrderByDescending(t => t.SentAt).FirstOrDefault();
        if (linked is not null) return new Link(linked.OpportunityId, linked.ContactId, "Thread");

        // 2) Indirizzo: referente con la stessa email, altrimenti organizzazione con la stessa email
        var addrs = counterpartList.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(a => a.ToLowerInvariant()).Distinct().ToList();
        if (addrs.Count == 0) return null;
        var cs = await contacts.FindByEmailsAsync(addrs, ct);
        var os = cs.Count == 0 ? await orgs.FindByEmailsAsync(addrs, ct) : [];
        var orgIds = cs.Select(c => c.OrganizationId).Concat(os.Select(o => o.Id)).Distinct().ToList();
        var candidates = await opps.FindForEmailLinkAsync(cs.Select(c => c.Id), orgIds, ct);

        // Preferenza: opportunita' con il referente collegato, poi dell'organizzazione; aperte prima, piu' recenti prima.
        static bool IsClosed(Opportunity o) => o.Stage is OpportunityStage.Confermato or OpportunityStage.Perso;
        var contactIds = cs.Select(c => c.Id).ToHashSet();
        var best = candidates
            .OrderByDescending(o => o.Contacts.Any(x => contactIds.Contains(x.ContactId)))
            .ThenBy(IsClosed)
            .ThenByDescending(o => o.UpdatedAt)
            .FirstOrDefault();
        var contact = best is null
            ? cs.FirstOrDefault()
            : cs.FirstOrDefault(c => best.Contacts.Any(x => x.ContactId == c.Id)) ?? cs.FirstOrDefault(c => c.OrganizationId == best.OrganizationId);
        if (best is null && contact is null) return null;
        return new Link(best?.Id, contact?.Id, "Address");
    }
}

public class EmailSyncService(
    IEmailRepository emails, IMailboxReader reader, IPasswordProtector protector, EmailLinker linker,
    IOptions<CrmOptions> options, TimeProvider clock, ILogger<EmailSyncService> logger)
{
    /// <summary>Sincronizza la casella (sola lettura). Mai invia email. Ritorna (importati, collegati).</summary>
    public async Task<EmailSyncResultDto> SyncAsync(bool force, CancellationToken ct)
    {
        var settings = await emails.GetSettingsAsync(ct);
        if (settings is null || !settings.Enabled || !settings.HasPassword)
            return new EmailSyncResultDto(0, 0, null);
        var opt = options.Value.Email;
        if (!force && !opt.SyncEnabled) return new EmailSyncResultDto(0, 0, null);

        var now = clock.GetUtcNow().UtcDateTime;
        var password = protector.Unprotect(settings.ProtectedPassword!);
        if (password is null)
        {
            settings.MarkSynced(now, "Password non decifrabile: reinseriscila nelle impostazioni.");
            await emails.SaveAsync(ct);
            return new EmailSyncResultDto(0, 0, "Password non decifrabile: reinseriscila nelle impostazioni.");
        }

        try
        {
            var info = new ImapConnectionInfo(settings.Host, settings.Port, settings.Security, settings.Username, password);
            var since = (settings.LastSyncAt?.AddDays(-1)) ?? now.AddDays(-Math.Max(1, opt.InitialDays));
            var known = await emails.GetKnownMessageIdsAsync(since.AddDays(-1), ct);
            var max = Math.Max(1, opt.MaxMessagesPerSync);

            var imported = 0;
            var linked = 0;
            var folders = new List<(string Name, EmailDirection Dir)> { (settings.Folder, EmailDirection.In) };
            if (!string.IsNullOrWhiteSpace(settings.SentFolder)) folders.Add((settings.SentFolder!, EmailDirection.Out));

            foreach (var (folder, dir) in folders)
            {
                var raws = await reader.FetchAsync(info, folder, since, max, known, ct);
                foreach (var r in raws.OrderBy(x => x.DateUtc))
                {
                    if (!known.Add(r.MessageId)) continue;
                    var threadKey = r.References.FirstOrDefault() ?? r.InReplyTo ?? r.MessageId;
                    var msg = EmailMessage.Create(r.MessageId, threadKey, r.InReplyTo, folder, r.Uid, dir,
                        r.FromAddress, r.FromName, string.Join(';', r.To), r.Subject, r.DateUtc, r.BodyText, settings.OwnerId);
                    var counterpart = dir == EmailDirection.In ? r.FromAddress : string.Join(';', r.To);
                    var link = await linker.FindAsync(msg, r.References, counterpart, ct);
                    if (link is not null)
                    {
                        msg.Link(link.OpportunityId, link.ContactId, link.Source);
                        linked++;
                    }
                    // Salvataggio immediato: il messaggio serve al collegamento dei successivi dello stesso thread.
                    await emails.AddMessagesAsync([msg], ct);
                    imported++;
                }
            }
            settings.MarkSynced(now, null);
            await emails.SaveAsync(ct);
            return new EmailSyncResultDto(imported, linked, null);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            // Mai loggare ne' salvare credenziali: solo tipo e messaggio dell'eccezione.
            logger.LogWarning("Sync IMAP fallita per {Account}: {Error}", $"{settings.Username}@{settings.Host}", ex.Message);
            settings.MarkSynced(now, $"{ex.GetType().Name}: {ex.Message}");
            await emails.SaveAsync(ct);
            return new EmailSyncResultDto(0, 0, ex.Message);
        }
    }
}

/// <summary>Candidati allegato: materiali condivisibili del tipo richiesto, con la versione approvata.</summary>
public static class MaterialCandidates
{
    public record Candidate(Material Material, MaterialVersion Version);

    public static List<Candidate> Select(IEnumerable<Material> materials, IReadOnlyCollection<MaterialKind> kinds, List<string> warnings)
    {
        var result = new List<Candidate>();
        foreach (var m in materials.Where(m => m.Visibility == MaterialVisibility.Condivisibile && kinds.Contains(m.Kind))
                     .OrderBy(m => m.Title, StringComparer.CurrentCultureIgnoreCase))
        {
            var v = m.ApprovedVersionId is { } id ? m.Versions.FirstOrDefault(x => x.Id == id) : null;
            if (v is null) { warnings.Add($"«{m.Title}»: nessuna versione approvata"); continue; }
            if (v.Url.Length == 0 && !v.HasFile) { warnings.Add($"«{m.Title}»: la versione approvata non ha ne' link ne' file"); continue; }
            result.Add(new Candidate(m, v));
        }
        return result;
    }

    public static RenderedMaterialDto ToDto(Candidate c) => new(c.Material.Id, c.Material.Title, c.Material.Kind, c.Version.Id,
        c.Version.Number, c.Version.Url.Length == 0 ? null : c.Version.Url,
        c.Version.HasFile ? new RenderedFileDto(c.Version.FileName ?? "allegato", c.Version.SizeBytes ?? 0) : null);
}

/// <summary>Compila un modello con i dati di opportunita' e referente. Solo bozza: nessuna spedizione.</summary>
public static class EmailTemplateRenderer
{
    public static EmailDraftDto Render(EmailTemplate t, string organization, string campaign, string? production,
        CrmContact? contact, IReadOnlyList<RenderedMaterialDto>? materials = null, IReadOnlyList<string>? warnings = null)
    {
        materials ??= [];
        var missing = new List<string>();
        string Fill(string text)
        {
            var sb = new StringBuilder(text);
            void Rep(string key, string? value, string label)
            {
                var token = "{" + key + "}";
                if (!sb.ToString().Contains(token, StringComparison.OrdinalIgnoreCase)) return;
                if (string.IsNullOrWhiteSpace(value))
                {
                    if (!missing.Contains(label)) missing.Add(label);
                    sb.Replace(token, "[" + label + " da completare]");
                }
                else sb.Replace(token, value);
            }
            Rep("organizzazione", organization, "organizzazione");
            Rep("campagna", campaign, "campagna");
            Rep("produzione", production, "produzione");
            Rep("referente", contact is null ? null : $"{contact.FirstName} {contact.LastName}".Trim(), "referente");
            Rep("nome", contact?.FirstName, "nome referente");
            return sb.ToString();
        }

        var list = MaterialsList(materials);
        // Il testo dei materiali puo' contenere graffe: riempi i segnaposto sul modello, poi inserisci l'elenco.
        const string marker = "\u0001MATERIALI\u0001";
        var withMarker = t.Body.Contains("{{materiali}}", StringComparison.OrdinalIgnoreCase)
            ? System.Text.RegularExpressions.Regex.Replace(t.Body, @"\{\{materiali\}\}", marker,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            : list.Length > 0 ? t.Body.TrimEnd() + "\n\n" + marker : t.Body;
        var filled = Fill(withMarker).Replace(marker, list);
        return new EmailDraftDto(contact?.Email ?? "", Fill(t.Subject), filled, missing, materials, warnings ?? []);
    }

    /// <summary>"- Titolo: url" per i link, "- Titolo (in allegato)" per i soli file.</summary>
    public static string MaterialsList(IReadOnlyList<RenderedMaterialDto> materials) =>
        string.Join("\n", materials.Select(m => m.Url is { } u ? $"- {m.Title}: {u}" : $"- {m.Title} (in allegato)"));
}
