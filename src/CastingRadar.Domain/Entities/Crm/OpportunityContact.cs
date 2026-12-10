namespace CastingRadar.Domain.Entities;

public class OpportunityContact
{
    public Guid OpportunityId { get; private set; }
    public Guid ContactId { get; private set; }
    public string? Role { get; private set; }

    private OpportunityContact() { }

    internal static OpportunityContact Create(Guid opportunityId, Guid contactId, string? role) =>
        new() { OpportunityId = opportunityId, ContactId = contactId, Role = CrmText.Norm(role) };

    internal void SetRole(string? role) => Role = CrmText.Norm(role);
}
