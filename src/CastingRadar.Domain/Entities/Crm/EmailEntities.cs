using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Entities;

/// <summary>
/// Configurazione IMAP (riga unica). La password e' sempre cifrata con Data Protection
/// (<see cref="ProtectedPassword"/>): mai in chiaro, mai nei log, mai nelle risposte API.
/// </summary>
public class ImapSettings
{
    public Guid Id { get; private set; }
    public string Host { get; private set; } = string.Empty;
    public int Port { get; private set; } = 993;
    /// <summary>SslOnConnect | StartTls. La validazione del certificato TLS e' sempre attiva (nessuna modalita' in chiaro).</summary>
    public string Security { get; private set; } = SslOnConnect;
    public string Username { get; private set; } = string.Empty;
    public string? ProtectedPassword { get; private set; }
    public string Folder { get; private set; } = "INBOX";
    /// <summary>Cartella della posta inviata (facoltativa): permette di collegare anche i messaggi in uscita.</summary>
    public string? SentFolder { get; private set; }
    public bool Enabled { get; private set; }
    /// <summary>URL "apri in webmail" con segnaposto {messageId}, {subject}, {from}, {uid} (URL-encoded).</summary>
    public string? WebmailUrlTemplate { get; private set; }
    public DateTime? LastSyncAt { get; private set; }
    public string? LastError { get; private set; }
    /// <summary>Se valorizzato, il Worker esegue una sincronizzazione al prossimo giro e lo azzera.</summary>
    public DateTime? SyncRequestedAt { get; private set; }
    public string? OwnerId { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public const string SslOnConnect = "SslOnConnect";
    public const string StartTls = "StartTls";

    private ImapSettings() { }

    public static ImapSettings CreateEmpty(string? ownerId = null) =>
        new() { Id = Guid.NewGuid(), OwnerId = CrmText.Norm(ownerId), UpdatedAt = DateTime.UtcNow };

    public bool HasPassword => !string.IsNullOrEmpty(ProtectedPassword);

    /// <summary>La password arriva gia' cifrata (null = invariata, "" = rimossa).</summary>
    public void Update(string host, int port, string security, string username, string folder, string? sentFolder,
        bool enabled, string? webmailUrlTemplate, string? protectedPassword)
    {
        if (string.IsNullOrWhiteSpace(host)) throw new DomainValidationException("Il server IMAP e' obbligatorio.");
        if (port is < 1 or > 65535) throw new DomainValidationException("Porta non valida.");
        if (security is not (SslOnConnect or StartTls))
            throw new DomainValidationException("Sicurezza non valida: ammessi SslOnConnect e StartTls.");
        if (string.IsNullOrWhiteSpace(username)) throw new DomainValidationException("L'utente e' obbligatorio.");
        var tpl = CrmText.Norm(webmailUrlTemplate);
        if (tpl is not null && !(tpl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                                 || tpl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)))
            throw new DomainValidationException("L'URL webmail deve iniziare con http:// o https://.");
        Host = host.Trim();
        Port = port;
        Security = security;
        Username = username.Trim();
        Folder = CrmText.Norm(folder) ?? "INBOX";
        SentFolder = CrmText.Norm(sentFolder);
        Enabled = enabled;
        WebmailUrlTemplate = tpl;
        if (protectedPassword is not null) ProtectedPassword = protectedPassword.Length == 0 ? null : protectedPassword;
        UpdatedAt = DateTime.UtcNow;
    }

    public void RequestSync() { SyncRequestedAt = DateTime.UtcNow; UpdatedAt = DateTime.UtcNow; }

    public void MarkSynced(DateTime when, string? error)
    {
        LastSyncAt = error is null ? when : LastSyncAt;
        LastError = error is null ? null : (error.Length > 500 ? error[..500] : error);
        SyncRequestedAt = null;
    }
}

/// <summary>Messaggio importato via IMAP (sola lettura sulla casella), collegato a opportunita' e referente.</summary>
public class EmailMessage
{
    public Guid Id { get; private set; }
    /// <summary>Header Message-Id (senza &lt; &gt;), univoco.</summary>
    public string MessageId { get; private set; } = string.Empty;
    /// <summary>Chiave del thread = Message-Id del primo messaggio della conversazione.</summary>
    public string ThreadKey { get; private set; } = string.Empty;
    public string? InReplyTo { get; private set; }
    public string Folder { get; private set; } = string.Empty;
    public long ImapUid { get; private set; }
    public EmailDirection Direction { get; private set; }
    public string FromAddress { get; private set; } = string.Empty;
    public string? FromName { get; private set; }
    /// <summary>Destinatari (To+Cc), indirizzi separati da ';'.</summary>
    public string ToAddresses { get; private set; } = string.Empty;
    public string Subject { get; private set; } = string.Empty;
    public DateTime SentAt { get; private set; }
    /// <summary>Corpo testuale troncato.</summary>
    public string? BodyText { get; private set; }
    public Guid? OpportunityId { get; private set; }
    public Guid? ContactId { get; private set; }
    /// <summary>Thread | Address | Manual (null = non collegata).</summary>
    public string? LinkSource { get; private set; }
    public string? OwnerId { get; private set; }
    public DateTime ImportedAt { get; private set; }

    public const int MaxBody = 20000;

    private EmailMessage() { }

    public static EmailMessage Create(string messageId, string threadKey, string? inReplyTo, string folder, long imapUid,
        EmailDirection direction, string fromAddress, string? fromName, string toAddresses, string? subject,
        DateTime sentAt, string? bodyText, string? ownerId = null)
    {
        if (string.IsNullOrWhiteSpace(messageId)) throw new DomainValidationException("Message-Id mancante.");
        var body = CrmText.Norm(bodyText);
        return new EmailMessage
        {
            Id = Guid.NewGuid(), MessageId = messageId.Trim(), ThreadKey = threadKey, InReplyTo = CrmText.Norm(inReplyTo),
            Folder = folder, ImapUid = imapUid, Direction = direction, FromAddress = fromAddress.Trim().ToLowerInvariant(),
            FromName = CrmText.Norm(fromName), ToAddresses = toAddresses, Subject = subject?.Trim() ?? "",
            SentAt = EconomicProposal.Utc(sentAt)!.Value,
            BodyText = body is { Length: > MaxBody } ? body[..MaxBody] : body,
            OwnerId = CrmText.Norm(ownerId), ImportedAt = DateTime.UtcNow,
        };
    }

    public void Link(Guid? opportunityId, Guid? contactId, string source)
    {
        OpportunityId = opportunityId;
        ContactId = contactId;
        LinkSource = opportunityId is null && contactId is null ? null : source;
    }
}

/// <summary>Modello di email: produce solo una bozza da copiare. Non c'e' alcun invio.</summary>
public class EmailTemplate
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Subject { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;
    /// <summary>Fase per cui il modello e' suggerito (facoltativa).</summary>
    public OpportunityStage? Stage { get; private set; }
    /// <summary>Tipi di materiale (condivisibile, versione approvata) proposti come allegati al modello.</summary>
    public List<MaterialKind> AttachmentKinds { get; private set; } = [];
    public string? OwnerId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private EmailTemplate() { }

    public static EmailTemplate Create(string name, string subject, string body, OpportunityStage? stage, string? ownerId = null,
        IEnumerable<MaterialKind>? attachmentKinds = null)
    {
        var t = new EmailTemplate { Id = Guid.NewGuid(), OwnerId = CrmText.Norm(ownerId), CreatedAt = DateTime.UtcNow };
        t.Update(name, subject, body, stage, attachmentKinds);
        return t;
    }

    /// <summary>attachmentKinds null = invariati.</summary>
    public void Update(string name, string subject, string body, OpportunityStage? stage,
        IEnumerable<MaterialKind>? attachmentKinds = null)
    {
        if (attachmentKinds is not null)
        {
            var kinds = attachmentKinds.Distinct().ToList();
            if (kinds.Any(k => !Enum.IsDefined(k))) throw new DomainValidationException("Tipo di materiale non valido.");
            AttachmentKinds = kinds;
        }
        if (string.IsNullOrWhiteSpace(name)) throw new DomainValidationException("Il nome e' obbligatorio.");
        if (string.IsNullOrWhiteSpace(body)) throw new DomainValidationException("Il testo e' obbligatorio.");
        Name = name.Trim();
        Subject = subject?.Trim() ?? "";
        Body = body;
        Stage = stage;
        UpdatedAt = DateTime.UtcNow;
    }
}
