namespace CastingRadar.Application.Crm;

/// <summary>Regole sui file caricati: tipi ammessi (estensione + content-type + magic bytes), dimensione massima, nome sanificato.</summary>
public static class AttachmentRules
{
    public const long MaxFileBytes = 15L * 1024 * 1024;
    public const long MaxEmlAttachmentsBytes = 20L * 1024 * 1024;

    private sealed record FileType(string Extension, string[] ContentTypes, string CanonicalContentType, Func<byte[], bool> Magic);

    private static bool StartsWith(byte[] b, params byte[] sig) => b.Length >= sig.Length && b.AsSpan(0, sig.Length).SequenceEqual(sig);

    private static readonly FileType[] Types =
    [
        new(".pdf", ["application/pdf"], "application/pdf", b => StartsWith(b, 0x25, 0x50, 0x44, 0x46, 0x2D)),
        new(".png", ["image/png"], "image/png", b => StartsWith(b, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A)),
        new(".jpg", ["image/jpeg"], "image/jpeg", b => StartsWith(b, 0xFF, 0xD8, 0xFF)),
        new(".jpeg", ["image/jpeg"], "image/jpeg", b => StartsWith(b, 0xFF, 0xD8, 0xFF)),
        new(".webp", ["image/webp"], "image/webp", b => b.Length >= 12 && StartsWith(b, 0x52, 0x49, 0x46, 0x46)
            && b.AsSpan(8, 4).SequenceEqual("WEBP"u8)),
        new(".docx", ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"],
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            b => StartsWith(b, 0x50, 0x4B, 0x03, 0x04)),
    ];

    public const string AllowedDescription = "PDF, PNG, JPEG, WEBP o DOCX";

    /// <summary>Restituisce il content-type canonico, oppure null con il motivo in <paramref name="error"/>.</summary>
    public static string? Validate(string? fileName, string? contentType, byte[] content, out string? error)
    {
        error = null;
        if (content.Length == 0) { error = "File vuoto."; return null; }
        if (content.Length > MaxFileBytes) { error = "File troppo grande (massimo 15 MB)."; return null; }
        var ext = Path.GetExtension(fileName ?? "").ToLowerInvariant();
        var type = Types.FirstOrDefault(t => t.Extension == ext);
        var ct = (contentType ?? "").Split(';')[0].Trim().ToLowerInvariant();
        if (type is null || !type.ContentTypes.Contains(ct) || !type.Magic(content))
        {
            error = $"Tipo di file non ammesso: sono consentiti {AllowedDescription}.";
            return null;
        }
        return type.CanonicalContentType;
    }

    /// <summary>Nome file sicuro per header e allegati: niente percorsi, caratteri di controllo o virgolette.</summary>
    public static string SanitizeFileName(string? name)
    {
        var n = Path.GetFileName((name ?? "").Replace('\\', '/'));
        var chars = n.Where(c => !char.IsControl(c) && c is not ('"' or '/' or '\\' or ':' or '*' or '?' or '<' or '>' or '|' or ';'))
            .ToArray();
        var clean = new string(chars).Trim().TrimStart('.');
        if (clean.Length > 120)
        {
            var ext = Path.GetExtension(clean);
            clean = clean[..(120 - ext.Length)] + ext;
        }
        return clean.Length == 0 ? "allegato" : clean;
    }
}
