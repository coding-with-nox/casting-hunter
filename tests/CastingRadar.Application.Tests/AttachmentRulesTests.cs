using System.Text;
using CastingRadar.Application.Crm;

namespace CastingRadar.Application.Tests;

/// <summary>Validazione upload: estensione + content-type + magic bytes, dimensione massima, nome sanificato.</summary>
public class AttachmentRulesTests
{
    private static readonly byte[] Pdf = [.. "%PDF-1.7\n"u8.ToArray(), 1, 2, 3];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0];
    private static readonly byte[] Jpg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0];
    private static readonly byte[] Webp = [.. "RIFF"u8.ToArray(), 1, 0, 0, 0, .. "WEBP"u8.ToArray(), 0];
    private static readonly byte[] Zip = [0x50, 0x4B, 0x03, 0x04, 0, 0];
    private const string Docx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    public static TheoryData<string, string, int> Valid => new()
    {
        { "a.pdf", "application/pdf", 0 },
        { "a.PNG", "image/png", 1 },
        { "a.jpg", "image/jpeg", 2 },
        { "a.jpeg", "image/jpeg", 2 },
        { "a.webp", "image/webp", 3 },
        { "a.docx", Docx, 4 },
    };

    private static byte[] Content(int i) => new[] { Pdf, Png, Jpg, Webp, Zip }[i];

    [Theory]
    [MemberData(nameof(Valid))]
    public void Accepts_matching_extension_contenttype_and_magic(string name, string ct, int content)
    {
        var res = AttachmentRules.Validate(name, ct, Content(content), out var error);
        Assert.Null(error);
        Assert.Equal(ct, res);
    }

    [Fact]
    public void Content_type_parameters_and_case_are_ignored()
    {
        Assert.Equal("application/pdf", AttachmentRules.Validate("a.pdf", "Application/PDF; charset=binary", Pdf, out _));
    }

    [Theory]
    [InlineData("a.pdf", "application/pdf", 1)] // PNG nascosto da PDF
    [InlineData("a.png", "image/png", 0)]
    [InlineData("a.jpg", "image/jpeg", 3)]
    [InlineData("a.webp", "image/webp", 1)]
    [InlineData("a.docx", Docx, 0)]
    [InlineData("a.pdf", "image/png", 0)] // content-type non coerente
    [InlineData("a.pdf", "", 0)]
    [InlineData("a.exe", "application/octet-stream", 4)]
    [InlineData("a.html", "text/html", 0)]
    [InlineData("noext", "application/pdf", 0)]
    [InlineData("a.pdf.exe", "application/pdf", 0)]
    public void Rejects_mismatching_or_unknown_types(string name, string ct, int content)
    {
        Assert.Null(AttachmentRules.Validate(name, ct, Content(content), out var error));
        Assert.Contains("Tipo di file non ammesso", error);
    }

    [Fact]
    public void Rejects_empty_file()
    {
        Assert.Null(AttachmentRules.Validate("a.pdf", "application/pdf", [], out var error));
        Assert.Equal("File vuoto.", error);
    }

    [Fact]
    public void Webp_requires_riff_and_webp_marker()
    {
        byte[] riffOnly = [.. "RIFF"u8.ToArray(), 1, 0, 0, 0, .. "WAVE"u8.ToArray()];
        Assert.Null(AttachmentRules.Validate("a.webp", "image/webp", riffOnly, out _));
    }

    [Fact]
    public void Size_limit_is_15_MB_inclusive()
    {
        var atLimit = new byte[AttachmentRules.MaxFileBytes];
        Pdf.CopyTo(atLimit, 0);
        Assert.NotNull(AttachmentRules.Validate("a.pdf", "application/pdf", atLimit, out _));

        var over = new byte[AttachmentRules.MaxFileBytes + 1];
        Pdf.CopyTo(over, 0);
        Assert.Null(AttachmentRules.Validate("a.pdf", "application/pdf", over, out var error));
        Assert.Contains("15 MB", error);
    }

    [Fact]
    public void Limits_are_15_and_20_MB()
    {
        Assert.Equal(15L * 1024 * 1024, AttachmentRules.MaxFileBytes);
        Assert.Equal(20L * 1024 * 1024, AttachmentRules.MaxEmlAttachmentsBytes);
    }

    [Theory]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData(@"c:\temp\evil.pdf", "evil.pdf")]
    [InlineData("a\"b;c.pdf", "abc.pdf")]
    [InlineData(".hidden.pdf", "hidden.pdf")]
    [InlineData("", "allegato")]
    [InlineData(null, "allegato")]
    [InlineData("///", "allegato")]
    [InlineData("Locandina finale.pdf", "Locandina finale.pdf")]
    public void SanitizeFileName_removes_paths_and_dangerous_chars(string? input, string expected)
    {
        Assert.Equal(expected, AttachmentRules.SanitizeFileName(input));
    }

    [Fact]
    public void SanitizeFileName_strips_control_chars_and_truncates_keeping_extension()
    {
        Assert.Equal("ab.pdf", AttachmentRules.SanitizeFileName("a\r\nb.pdf"));
        var s = AttachmentRules.SanitizeFileName(new string('x', 300) + ".pdf");
        Assert.Equal(120, s.Length);
        Assert.EndsWith(".pdf", s);
    }
}
