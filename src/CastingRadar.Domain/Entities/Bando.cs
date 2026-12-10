using System.Security.Cryptography;
using System.Text;
using CastingRadar.Domain.Enums;
using CastingRadar.Domain.Text;

namespace CastingRadar.Domain.Entities;

public class Bando
{
    public Guid Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string IssuerName { get; private set; } = string.Empty;
    public string IssuerType { get; private set; } = string.Empty;
    public string SourceName { get; private set; } = string.Empty;
    public string SourceUrl { get; private set; } = string.Empty;
    public string? ApplicationUrl { get; private set; }
    public DateTime? PublishedAt { get; private set; }
    public DateTime? Deadline { get; private set; }
    public string? Location { get; private set; }
    public string? Discipline { get; private set; }
    public string? Role { get; private set; }
    public string BodyText { get; private set; } = string.Empty;
    public bool IsPublic { get; private set; }
    public decimal ConfidenceScore { get; private set; }
    public string Status { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }
    public string ContentHash { get; private set; } = string.Empty;
    /// <summary>null = non valutato, "Considerato" = interesse, "Escluso" = scartato</summary>
    public string? UserStatus { get; private set; }

    // Provenienza (connettori, design §2.2/§3.6). Tutti null per le righe storiche.
    public int? DataSourceId { get; private set; }
    /// <summary>Id stabile nella fonte (id avviso PVL, id SEDIA, ...).</summary>
    public string? ExternalId { get; private set; }
    /// <summary>Data del run che ha prodotto la riga.</summary>
    public DateTime? FetchedAt { get; private set; }
    public Destinatario? Destinatario { get; private set; }
    /// <summary>null = n/d (righe storiche); i dati da connettore nascono DaVerificare.</summary>
    public Reliability? VerificationStatus { get; private set; }
    /// <summary>Null finche' un umano non verifica.</summary>
    public DateTime? VerifiedAt { get; private set; }

    private Bando() { }

    public static Bando Create(
        string title,
        string issuerName,
        string issuerType,
        string sourceName,
        string sourceUrl,
        string bodyText,
        bool isPublic,
        decimal confidenceScore,
        string status,
        string? applicationUrl = null,
        DateTime? publishedAt = null,
        DateTime? deadline = null,
        string? location = null,
        string? discipline = null,
        string? role = null,
        int? dataSourceId = null,
        string? externalId = null,
        DateTime? fetchedAt = null,
        Destinatario? destinatario = null,
        Reliability? verificationStatus = null,
        DateTime? verifiedAt = null)
    {
        var hash = ComputeHash(title, issuerName, sourceUrl);
        return new Bando
        {
            Id = Guid.NewGuid(),
            Title = title,
            IssuerName = issuerName,
            IssuerType = issuerType,
            SourceName = sourceName,
            SourceUrl = sourceUrl,
            ApplicationUrl = applicationUrl,
            PublishedAt = NormalizeUtc(publishedAt),
            Deadline = NormalizeUtc(deadline),
            Location = location,
            Discipline = discipline,
            Role = role,
            BodyText = TextSanitizer.Clean(bodyText),
            IsPublic = isPublic,
            ConfidenceScore = confidenceScore,
            Status = status,
            CreatedAt = DateTime.UtcNow,
            ContentHash = hash,
            DataSourceId = dataSourceId,
            ExternalId = externalId,
            FetchedAt = NormalizeUtc(fetchedAt),
            Destinatario = destinatario,
            VerificationStatus = verificationStatus,
            VerifiedAt = NormalizeUtc(verifiedAt)
        };
    }

    /// <summary>Backfill: ripulisce BodyText da markup/template residui. Non tocca ContentHash. True se modificato.</summary>
    public bool SanitizeText()
    {
        var cleaned = TextSanitizer.Clean(BodyText);
        if (cleaned == BodyText) return false;
        BodyText = cleaned;
        return true;
    }

    public void SetUserStatus(string? status) => UserStatus = status;

    /// <summary>Verifica umana della provenienza/dati del bando.</summary>
    public void SetVerification(Reliability status, DateTime? verifiedAt)
    {
        VerificationStatus = status;
        VerifiedAt = NormalizeUtc(verifiedAt);
    }

    private static DateTime? NormalizeUtc(DateTime? value)
    {
        if (!value.HasValue)
        {
            return null;
        }

        return value.Value.Kind == DateTimeKind.Utc
            ? value
            : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);
    }

    public static string ComputeHash(string title, string issuerName, string sourceUrl)
    {
        var input = $"{title.Trim().ToLowerInvariant()}|{issuerName.Trim().ToLowerInvariant()}|{sourceUrl.Trim().ToLowerInvariant()}";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
