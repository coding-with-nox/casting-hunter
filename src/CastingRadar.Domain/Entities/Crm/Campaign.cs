namespace CastingRadar.Domain.Entities;

public class Campaign
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public Guid ProductionId { get; private set; }
    public string? Territory { get; private set; }
    public string? Strategy { get; private set; }
    /// <summary>Responsabile (testo libero finché non c'è l'utenza Keycloak).</summary>
    public string? Manager { get; private set; }
    public string? Objectives { get; private set; }
    public string Status { get; private set; } = string.Empty;
    public string? OwnerId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private Campaign() { }

    public static Campaign Create(
        string name, Guid productionId, string status, string? territory = null, string? strategy = null,
        string? manager = null, string? objectives = null, string? ownerId = null, Guid? id = null)
    {
        var c = new Campaign
        {
            Id = id ?? Guid.NewGuid(),
            OwnerId = CrmText.Norm(ownerId),
            CreatedAt = DateTime.UtcNow,
        };
        c.Update(name, productionId, status, territory, strategy, manager, objectives);
        return c;
    }

    public void Update(string name, Guid productionId, string status, string? territory, string? strategy,
        string? manager, string? objectives)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainValidationException("Il nome e' obbligatorio.");
        if (string.IsNullOrWhiteSpace(status)) throw new DomainValidationException("Lo stato e' obbligatorio.");
        Name = name.Trim();
        ProductionId = productionId;
        Status = status.Trim();
        Territory = CrmText.Norm(territory);
        Strategy = CrmText.Norm(strategy);
        Manager = CrmText.Norm(manager);
        Objectives = CrmText.Norm(objectives);
        UpdatedAt = DateTime.UtcNow;
    }
}
