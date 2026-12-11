using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Entities;

/// <summary>
/// Materiale collegato a produzione e/o opportunita'. Ogni versione ha un numero progressivo, un link esterno
/// (Drive, YouTube, ecc.) e/o un file caricato; una sola versione puo' essere approvata.
/// <see cref="Url"/> e' il link dell'ultima versione (stringa vuota se quella versione ha solo il file).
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
        var latest = _versions.OrderByDescending(x => x.Number).FirstOrDefault();
        if (latest is not null && normalized.Length == 0 && !latest.HasFile)
            throw new DomainValidationException("Serve un link o un file: la versione non puo' restare senza entrambi.");
        Title = title.Trim();
        Url = normalized;
        Kind = kind;
        Notes = CrmText.Norm(notes);
        if (visibility is { } v) Visibility = v;
        latest?.SetUrl(normalized);
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Nuova versione con numero progressivo e link proprio (facoltativo se si caricherà subito un file); diventa il link
    /// corrente del materiale.
    /// </summary>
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
        var target = _versions.FirstOrDefault(v => v.Id == versionId)
            ?? throw new DomainValidationException("Versione non trovata.");
        if (target.Url.Length == 0 && !target.HasFile)
            throw new DomainValidationException("Non si approva una versione senza link e senza file.");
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

    public MaterialVersion? FindVersion(Guid versionId) => _versions.FirstOrDefault(v => v.Id == versionId);

    /// <summary>Associa il file caricato alla versione. Restituisce la chiave del file precedente (da cancellare dallo storage).</summary>
    public string? AttachFile(Guid versionId, string fileName, string contentType, long sizeBytes, string storageKey)
    {
        var v = FindVersion(versionId) ?? throw new DomainValidationException("Versione non trovata.");
        var old = v.StorageKey;
        v.SetFile(fileName, contentType, sizeBytes, storageKey);
        UpdatedAt = DateTime.UtcNow;
        return old;
    }

    /// <summary>Rimuove il file dalla versione (che deve restare con un link). Restituisce la chiave da cancellare dallo storage.</summary>
    public string? DetachFile(Guid versionId)
    {
        var v = FindVersion(versionId) ?? throw new DomainValidationException("Versione non trovata.");
        if (!v.HasFile) return null;
        if (v.Url.Length == 0)
            throw new DomainValidationException("La versione resterebbe senza link e senza file: aggiungi prima un link.");
        var old = v.StorageKey;
        v.ClearFile();
        UpdatedAt = DateTime.UtcNow;
        return old;
    }

    /// <summary>Link http/https oppure stringa vuota se non indicato (il vincolo link-o-file e' applicato nei metodi di modifica).</summary>
    internal static string NormalizeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return string.Empty;
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new DomainValidationException("L'indirizzo deve essere un link http o https.");
        return uri.AbsoluteUri;
    }
}

/// <summary>Versione di un materiale: numero progressivo (da 1), link esterno e/o file caricato (storage interno).</summary>
public class MaterialVersion
{
    public Guid Id { get; private set; }
    public Guid MaterialId { get; private set; }
    public int Number { get; private set; }
    public string Url { get; private set; } = string.Empty;
    public string? Notes { get; private set; }
    public string? OwnerId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    /// <summary>Nome originale del file (solo per la visualizzazione/download, mai usato come percorso).</summary>
    public string? FileName { get; private set; }
    public string? ContentType { get; private set; }
    public long? SizeBytes { get; private set; }
    /// <summary>Chiave interna nello storage (GUID): non e' mai esposta all'esterno.</summary>
    public string? StorageKey { get; private set; }

    public bool HasFile => StorageKey is not null;

    private MaterialVersion() { }

    internal static MaterialVersion Create(Guid materialId, int number, string url, string? notes, string? ownerId) => new()
    {
        Id = Guid.NewGuid(), MaterialId = materialId, Number = number, Url = url, Notes = CrmText.Norm(notes),
        OwnerId = CrmText.Norm(ownerId), CreatedAt = DateTime.UtcNow,
    };

    internal void SetUrl(string url) => Url = url;

    internal void SetFile(string fileName, string contentType, long sizeBytes, string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey)) throw new DomainValidationException("Chiave di storage mancante.");
        FileName = fileName; ContentType = contentType; SizeBytes = sizeBytes; StorageKey = storageKey;
    }

    internal void ClearFile() { FileName = null; ContentType = null; SizeBytes = null; StorageKey = null; }
}
