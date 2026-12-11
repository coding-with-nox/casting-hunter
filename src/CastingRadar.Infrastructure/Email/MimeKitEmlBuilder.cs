using CastingRadar.Application.Crm;
using MimeKit;

namespace CastingRadar.Infrastructure.Email;

/// <summary>Costruisce un .eml con header X-Unsent: il client di posta lo apre come bozza. Nessun invio.</summary>
public sealed class MimeKitEmlBuilder : IEmlBuilder
{
    public byte[] Build(EmlDraft draft)
    {
        var msg = new MimeMessage();
        if (MailboxAddress.TryParse(draft.From ?? "", out var from)) msg.From.Add(from);
        if (MailboxAddress.TryParse(draft.To ?? "", out var to)) msg.To.Add(to);
        msg.Subject = draft.Subject;
        msg.Headers.Remove(HeaderId.MessageId); // evita di includere il nome host della macchina
        msg.Headers.Add("X-Unsent", "1");

        var body = new BodyBuilder { TextBody = draft.Body };
        foreach (var a in draft.Attachments)
        {
            var ct = ContentType.Parse(a.ContentType);
            var part = body.Attachments.Add(a.FileName, a.Content, ct);
            part.ContentDisposition.FileName = a.FileName;
        }
        msg.Body = body.ToMessageBody();
        using var ms = new MemoryStream();
        msg.WriteTo(ms);
        return ms.ToArray();
    }
}
