using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Entities;

public class OpportunityStageChange
{
    public Guid Id { get; private set; }
    public Guid OpportunityId { get; private set; }
    public DateTime ChangedAt { get; private set; }
    /// <summary>Utente che ha cambiato fase (null = utente unico).</summary>
    public string? OwnerId { get; private set; }
    /// <summary>null per la fase iniziale alla creazione.</summary>
    public OpportunityStage? FromStage { get; private set; }
    public OpportunityStage ToStage { get; private set; }
    public string? Note { get; private set; }

    private OpportunityStageChange() { }

    internal static OpportunityStageChange Create(Guid opportunityId, OpportunityStage? from, OpportunityStage to,
        string? ownerId, string? note) =>
        new()
        {
            Id = Guid.NewGuid(), OpportunityId = opportunityId, ChangedAt = DateTime.UtcNow,
            FromStage = from, ToStage = to, OwnerId = CrmText.Norm(ownerId), Note = CrmText.Norm(note),
        };
}
