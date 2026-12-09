namespace CastingRadar.Domain.Entities;

/// <summary>Relazione N:N organizzazione - campagna.</summary>
public class OrganizationCampaign
{
    public Guid OrganizationId { get; private set; }
    public Guid CampaignId { get; private set; }

    private OrganizationCampaign() { }

    public static OrganizationCampaign Create(Guid organizationId, Guid campaignId) =>
        new() { OrganizationId = organizationId, CampaignId = campaignId };
}
