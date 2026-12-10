using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Entities;

public class CrmOrganization
{
    private readonly List<OrganizationCampaign> _campaignLinks = [];

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    /// <summary>Categorie multiple (non esclusive, spec §4.1).</summary>
    public List<string> Categories { get; private set; } = [];
    public string? Address { get; private set; }
    public string? PostalCode { get; private set; }
    public string? City { get; private set; }
    public string? Province { get; private set; }
    public string? Region { get; private set; }
    public string? Country { get; private set; }
    public string? Website { get; private set; }
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public int? Capacity { get; private set; }
    public string? SpacesAndTech { get; private set; }
    public string? Programming { get; private set; }
    /// <summary>Chiave di deduplica per le fonti open data. Indice univoco filtrato (non null).</summary>
    public string? CodiceFiscale { get; private set; }
    public string? SourceUrl { get; private set; }
    public string? SourceText { get; private set; }
    public DateTime? VerifiedAt { get; private set; }
    public Reliability Reliability { get; private set; }
    public string? Notes { get; private set; }
    /// <summary>TeatroContact.TeatroName di origine, se importata dallo scraper.</summary>
    public string? TeatroContactName { get; private set; }
    public string? OwnerId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public IReadOnlyCollection<OrganizationCampaign> CampaignLinks => _campaignLinks;

    private CrmOrganization() { }

    public static CrmOrganization Create(
        string name, IEnumerable<string>? categories = null, string? city = null, string? region = null,
        Reliability reliability = Reliability.DaVerificare, string? sourceText = null,
        string? teatroContactName = null, string? ownerId = null, Guid? id = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainValidationException("Il nome e' obbligatorio.");
        return new CrmOrganization
        {
            Id = id ?? Guid.NewGuid(),
            Name = name.Trim(),
            Categories = CleanCategories(categories),
            City = CrmText.Norm(city),
            Region = CrmText.Norm(region),
            Reliability = reliability,
            SourceText = CrmText.Norm(sourceText),
            TeatroContactName = CrmText.Norm(teatroContactName),
            OwnerId = CrmText.Norm(ownerId),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
    }

    public void Update(
        string name, IEnumerable<string>? categories, string? address, string? postalCode, string? city,
        string? province, string? region, string? country, string? website, string? email, string? phone,
        int? capacity, string? spacesAndTech, string? programming, string? codiceFiscale, string? sourceUrl,
        string? sourceText, DateTime? verifiedAt, Reliability reliability, string? notes)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainValidationException("Il nome e' obbligatorio.");
        if (capacity is < 0) throw new DomainValidationException("Capienza non valida.");
        Name = name.Trim();
        Categories = CleanCategories(categories);
        Address = CrmText.Norm(address);
        PostalCode = CrmText.Norm(postalCode);
        City = CrmText.Norm(city);
        Province = CrmText.Norm(province);
        Region = CrmText.Norm(region);
        Country = CrmText.Norm(country);
        Website = CrmText.Norm(website);
        Email = CrmText.Norm(email)?.ToLowerInvariant();
        Phone = CrmText.Norm(phone);
        Capacity = capacity;
        SpacesAndTech = CrmText.Norm(spacesAndTech);
        Programming = CrmText.Norm(programming);
        CodiceFiscale = CrmText.Norm(codiceFiscale)?.ToUpperInvariant();
        SourceUrl = CrmText.Norm(sourceUrl);
        SourceText = CrmText.Norm(sourceText);
        VerifiedAt = verifiedAt is null ? null : DateTime.SpecifyKind(verifiedAt.Value, DateTimeKind.Utc);
        Reliability = reliability;
        Notes = CrmText.Norm(notes);
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>Imposta i dati grezzi importati da TeatroContact (restano "da verificare").</summary>
    public void ApplyImportedContact(string? address, string? website, string? email, string? phone, string? sourceUrl)
    {
        Address = CrmText.Norm(address);
        Website = CrmText.Norm(website);
        Email = CrmText.Norm(email)?.ToLowerInvariant();
        Phone = CrmText.Norm(phone);
        SourceUrl = CrmText.Norm(sourceUrl);
    }

    /// <summary>
    /// Fusione da lead di un connettore: compila SOLO i campi ancora vuoti, non sovrascrive mai il lavoro umano e non
    /// tocca affidabilita' ne' verifica. Restituisce true se qualcosa e' cambiato.
    /// </summary>
    public bool MergeLead(string? city, string? province, string? region, string? website, string? codiceFiscale,
        string? sourceUrl, string? sourceText)
    {
        var changed = false;
        void Fill(string? current, string? incoming, Action<string> set)
        {
            if (current is null && CrmText.Norm(incoming) is { } v) { set(v); changed = true; }
        }
        Fill(City, city, v => City = v);
        Fill(Province, province, v => Province = v);
        Fill(Region, region, v => Region = v);
        Fill(Website, website, v => Website = v);
        Fill(CodiceFiscale, codiceFiscale, v => CodiceFiscale = v.ToUpperInvariant());
        Fill(SourceUrl, sourceUrl, v => SourceUrl = v);
        Fill(SourceText, sourceText, v => SourceText = v);
        if (changed) UpdatedAt = DateTime.UtcNow;
        return changed;
    }

    /// <summary>Sostituisce le campagne collegate.</summary>
    public void SetCampaigns(IEnumerable<Guid> campaignIds)
    {
        var wanted = campaignIds.Distinct().ToHashSet();
        _campaignLinks.RemoveAll(l => !wanted.Contains(l.CampaignId));
        foreach (var cid in wanted.Where(c => _campaignLinks.All(l => l.CampaignId != c)))
            _campaignLinks.Add(OrganizationCampaign.Create(Id, cid));
        UpdatedAt = DateTime.UtcNow;
    }

    public void LinkCampaign(Guid campaignId)
    {
        if (_campaignLinks.All(l => l.CampaignId != campaignId))
            _campaignLinks.Add(OrganizationCampaign.Create(Id, campaignId));
    }

    private static List<string> CleanCategories(IEnumerable<string>? categories) =>
        (categories ?? []).Select(c => c?.Trim() ?? "").Where(c => c.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
}
