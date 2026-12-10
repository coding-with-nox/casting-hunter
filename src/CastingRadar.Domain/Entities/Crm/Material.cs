using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Entities;

/// <summary>
/// Materiale come link esterno (Drive, YouTube, ecc.): nessun file viene salvato. Collegato a produzione e/o opportunita'.
/// Ogni versione ha un numero progressivo e il proprio link; una sola versione puo' essere approvata.
/// <see cref="Url"/> e' sempre il link dell'ultima versione (o il link originale per i materiali senza versioni).
/// </summary>
public class Material
{
    private readonly List<MaterialVersion> _versions = [];

    public Guid Id { get; private set; }
    public Guid? ProductionId { get; private set; }
    public Guid? OpportunityId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Url { get; private set; } = string.Empty;
    public MaterialKind Kind { get; private set; }
    public string? Notes { get; private set; }
    public MaterialVisibility Visibility { get; private set; }
    public Guid? ApprovedVersionId { get; private set; }
    public DateTime? ApprovedAt { get; private set; }
    public string? OwnerId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public IReadOnlyCollection<MaterialVersion> Versions => _versions;

    private Material() { }

    public static Material Create(Guid? productionId, Guid? opportunityId, string title, string url, MaterialKind kind,
        string? notes, string? ownerId = null, MaterialVisibility visibility = MaterialVisibility.Interno)
    {
        if (productionId is null && opportunityId is null)
            throw new DomainValidationException("Il materiale deve essere collegato a una produzione o a un'opportunita'.");
        var m = new Material
        {
            Id = Guid.NewGuid(), ProductionId = productionId, OpportunityId = opportunityId,
            OwnerId = CrmText.Norm(ownerId), CreatedAt = DateTime.UtcNow,
        };
        m.Update(title, url, kind, notes, visibility);
        m._versions.Add(MaterialVersion.Create(m.Id, 1, m.Url, null, ownerId));
        return m;
    }

    /// <summary>Aggiorna i dati; il nuovo link corregge la versione piu' recente (per un nuovo link usare <see cref="AddVersion"/>).</summary>
    public void Update(string title, string url, MaterialKind kind, string? notes, MaterialVisibility? visibility = null)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new DomainValidationException("Il titolo e' obbligatorio.");
        var normalized = NormalizeUrl(url);
        Title = title.Trim();
        Url = normalized;
        Kind = kind;
        Notes = CrmText.Norm(notes);
        if (visibility is { } v) Visibility = v;
        _versions.OrderByDescending(x => x.Number).FirstOrDefault()?.SetUrl(normalized);
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>Nuova versione con numero progressivo e link proprio; diventa il link corrente del materiale.</summary>
    public MaterialVersion AddVersion(string url, string? notes, string? ownerId = null)
    {
        var next = (_versions.Count == 0 ? 0 : _versions.Max(v => v.Number)) + 1;
        var v = MaterialVersion.Create(Id, next, NormalizeUrl(url), notes, ownerId);
        _versions.Add(v);
        Url = v.Url;
        UpdatedAt = DateTime.UtcNow;
        return v;
    }

    /// <summary>Approva una versione (le altre restano ma non approvate: una sola approvata per materiale).</summary>
    public void ApproveVersion(Guid versionId)
    {
        if (_versions.All(v => v.Id != versionId)) throw new DomainValidationException("Versione non trovata.");
        ApprovedVersionId = versionId;
        ApprovedAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
    }

    public void ClearApproval()
    {
        ApprovedVersionId = null;
        ApprovedAt = null;
        UpdatedAt = DateTime.UtcNow;
    }

    public bool RemoveVersion(Guid versionId)
    {
        var v = _versions.FirstOrDefault(x => x.Id == versionId);
        if (v is null) return false;
        if (ApprovedVersionId == versionId)
            throw new DomainValidationException("La versione approvata non si elimina: rimuovi prima l'approvazione.");
        if (_versions.Count == 1) throw new DomainValidationException("Un materiale deve avere almeno una versione.");
        _versions.Remove(v);
        Url = _versions.OrderByDescending(x => x.Number).First().Url;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }

    internal static string NormalizeUrl(string? url)
    {
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new DomainValidationException("L'indirizzo deve essere un link http o https.");
        return uri.AbsoluteUri;
    }
}

/// <summary>Versione di un materiale: numero progressivo (da 1) e link esterno.</summary>
public class MaterialVersion
{
    public Guid Id { get; private set; }
    public Guid MaterialId { get; private set; }
    public int Number { get; private set; }
    public string Url { get; private set; } = string.Empty;
    public string? Notes { get; private set; }
    public string? OwnerId { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private MaterialVersion() { }

    internal static MaterialVersion Create(Guid materialId, int number, string url, string? notes, string? ownerId) => new()
    {
        Id = Guid.NewGuid(), MaterialId = materialId, Number = number, Url = url, Notes = CrmText.Norm(notes),
        OwnerId = CrmText.Norm(ownerId), CreatedAt = DateTime.UtcNow,
    };

    internal void SetUrl(string url) => Url = url;
}
