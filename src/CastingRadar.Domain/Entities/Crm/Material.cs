using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Entities;

/// <summary>Materiale come link esterno (Drive, YouTube, ecc.): nessun file viene salvato. Collegato a produzione e/o opportunita'.</summary>
public class Material
{
    public Guid Id { get; private set; }
    public Guid? ProductionId { get; private set; }
    public Guid? OpportunityId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Url { get; private set; } = string.Empty;
    public MaterialKind Kind { get; private set; }
    public string? Notes { get; private set; }
    public string? OwnerId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private Material() { }

    public static Material Create(Guid? productionId, Guid? opportunityId, string title, string url, MaterialKind kind,
        string? notes, string? ownerId = null)
    {
        if (productionId is null && opportunityId is null)
            throw new DomainValidationException("Il materiale deve essere collegato a una produzione o a un'opportunita'.");
        var m = new Material
        {
            Id = Guid.NewGuid(), ProductionId = productionId, OpportunityId = opportunityId,
            OwnerId = CrmText.Norm(ownerId), CreatedAt = DateTime.UtcNow,
        };
        m.Update(title, url, kind, notes);
        return m;
    }

    public void Update(string title, string url, MaterialKind kind, string? notes)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new DomainValidationException("Il titolo e' obbligatorio.");
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new DomainValidationException("L'indirizzo deve essere un link http o https.");
        Title = title.Trim();
        Url = uri.AbsoluteUri;
        Kind = kind;
        Notes = CrmText.Norm(notes);
        UpdatedAt = DateTime.UtcNow;
    }
}
