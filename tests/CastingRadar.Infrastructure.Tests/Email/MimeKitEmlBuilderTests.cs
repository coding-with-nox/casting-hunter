using System.Text;
using CastingRadar.Application.Crm;
using CastingRadar.Infrastructure.Email;
using MimeKit;

namespace CastingRadar.Infrastructure.Tests.Email;

public class MimeKitEmlBuilderTests
{
    private static readonly byte[] Pdf = "%PDF-1.7 test"u8.ToArray();

    private static (string Raw, MimeMessage Msg) Build(EmlDraft draft)
    {
        var bytes = new MimeKitEmlBuilder().Build(draft);
        using var ms = new MemoryStream(bytes);
        return (Encoding.UTF8.GetString(bytes), MimeMessage.Load(ms));
    }

    [Fact]
    public void Draft_has_unsent_header_to_subject_and_body()
    {
        var (raw, msg) = Build(new EmlDraft(null, "mario@example.org", "Proposta è", "Ciao\nMondo", []));
        Assert.Equal("1", msg.Headers["X-Unsent"]);
        Assert.Contains("X-Unsent: 1", raw);
        Assert.Equal("mario@example.org", msg.To.Mailboxes.Single().Address);
        Assert.Equal("Proposta è", msg.Subject);
        Assert.Contains("Ciao", msg.TextBody);
        Assert.Contains("Mondo", msg.TextBody);
        Assert.Empty(msg.Attachments);
    }

    [Fact]
    public void From_is_empty_when_not_configured_and_set_when_valid()
    {
        Assert.Empty(Build(new EmlDraft(null, null, "S", "B", [])).Msg.From);
        Assert.Empty(Build(new EmlDraft("non un indirizzo", null, "S", "B", [])).Msg.From);
        Assert.Equal("me@example.org", Build(new EmlDraft("me@example.org", null, "S", "B", [])).Msg.From.Mailboxes.Single().Address);
    }

    [Fact]
    public void Missing_or_invalid_recipient_leaves_To_empty()
    {
        Assert.Empty(Build(new EmlDraft(null, null, "S", "B", [])).Msg.To);
        Assert.Empty(Build(new EmlDraft(null, "###", "S", "B", [])).Msg.To);
    }

    [Fact]
    public void No_message_id_header_and_no_machine_hostname_leak()
    {
        var (raw, msg) = Build(new EmlDraft("me@example.org", "a@example.org", "S", "B", []));
        Assert.Null(msg.MessageId);
        Assert.DoesNotContain("Message-Id", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Environment.MachineName, raw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Attachments_keep_original_name_type_and_content()
    {
        var (_, msg) = Build(new EmlDraft(null, "a@example.org", "S", "B",
        [
            new EmlAttachment("Locandina finale.pdf", "application/pdf", Pdf),
            new EmlAttachment("foto.png", "image/png", [0x89, 0x50, 0x4E, 0x47]),
        ]));

        var parts = msg.Attachments.OfType<MimePart>().ToList();
        Assert.Equal(2, parts.Count);
        Assert.Equal("Locandina finale.pdf", parts[0].FileName);
        Assert.Equal("application/pdf", parts[0].ContentType.MimeType);
        using var ms = new MemoryStream();
        parts[0].Content.DecodeTo(ms);
        Assert.Equal(Pdf, ms.ToArray());
        Assert.Equal("foto.png", parts[1].FileName);
        Assert.Equal("image/png", parts[1].ContentType.MimeType);
        Assert.Contains("Ciao", Build(new EmlDraft(null, null, "S", "Ciao", [])).Msg.TextBody);
    }

    [Fact]
    public void Body_is_still_readable_with_attachments()
    {
        var (_, msg) = Build(new EmlDraft(null, null, "S", "Testo del corpo", [new EmlAttachment("a.pdf", "application/pdf", Pdf)]));
        Assert.Contains("Testo del corpo", msg.TextBody);
    }
}
