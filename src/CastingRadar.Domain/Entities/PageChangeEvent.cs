namespace CastingRadar.Domain.Entities;

/// <summary>Cambio rilevato su una pagina monitorata. Il primo rilievo (baseline) non genera evento.</summary>
public class PageChangeEvent
{
    public int Id { get; private set; }
    public int DataSourceId { get; private set; }
    public string Url { get; private set; } = string.Empty;
    public string? Title { get; private set; }
    public string? PreviousHash { get; private set; }
    public string NewHash { get; private set; } = string.Empty;
    public DateTime DetectedAt { get; private set; }
    /// <summary>null = da rivedere.</summary>
    public DateTime? ReviewedAt { get; private set; }

    private PageChangeEvent() { }

    public static PageChangeEvent Create(
        int dataSourceId, string url, string? previousHash, string newHash, DateTime detectedAt, string? title = null)
    {
        if (string.IsNullOrWhiteSpace(url)) throw new DomainValidationException("Url obbligatorio");
        if (string.IsNullOrWhiteSpace(newHash)) throw new DomainValidationException("NewHash obbligatorio");
        return new PageChangeEvent
        {
            DataSourceId = dataSourceId, Url = url, Title = title, PreviousHash = previousHash, NewHash = newHash,
            DetectedAt = detectedAt.Kind == DateTimeKind.Utc ? detectedAt : DateTime.SpecifyKind(detectedAt, DateTimeKind.Utc),
        };
    }

    public void SetReviewed(bool reviewed, DateTime now) =>
        ReviewedAt = reviewed ? (now.Kind == DateTimeKind.Utc ? now : DateTime.SpecifyKind(now, DateTimeKind.Utc)) : null;
}
