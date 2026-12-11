namespace CastingRadar.Application.Crm;

public record EmlAttachment(string FileName, string ContentType, byte[] Content);

/// <summary>Bozza di messaggio: nessun invio, il file .eml si apre nel client di posta come bozza.</summary>
public record EmlDraft(string? From, string? To, string Subject, string Body, IReadOnlyList<EmlAttachment> Attachments);

public interface IEmlBuilder
{
    byte[] Build(EmlDraft draft);
}
