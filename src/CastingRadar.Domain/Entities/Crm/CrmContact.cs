namespace CastingRadar.Domain.Entities;

public class CrmContact
{
    public Guid Id { get; private set; }
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string? Role { get; private set; }
    public Guid OrganizationId { get; private set; }
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public string? SourceText { get; private set; }
    public string? Notes { get; private set; }
    public string? OwnerId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private CrmContact() { }

    public static CrmContact Create(
        string firstName, string lastName, Guid organizationId, string? role = null, string? email = null,
        string? phone = null, string? sourceText = null, string? notes = null, string? ownerId = null)
    {
        var c = new CrmContact { Id = Guid.NewGuid(), OwnerId = CrmText.Norm(ownerId), CreatedAt = DateTime.UtcNow };
        c.Update(firstName, lastName, organizationId, role, email, phone, sourceText, notes);
        return c;
    }

    public void Update(string firstName, string lastName, Guid organizationId, string? role, string? email,
        string? phone, string? sourceText, string? notes)
    {
        if (string.IsNullOrWhiteSpace(firstName) && string.IsNullOrWhiteSpace(lastName))
            throw new DomainValidationException("Nome o cognome obbligatorio.");
        FirstName = firstName?.Trim() ?? "";
        LastName = lastName?.Trim() ?? "";
        OrganizationId = organizationId;
        Role = CrmText.Norm(role);
        Email = CrmText.Norm(email)?.ToLowerInvariant();
        Phone = CrmText.Norm(phone);
        SourceText = CrmText.Norm(sourceText);
        Notes = CrmText.Norm(notes);
        UpdatedAt = DateTime.UtcNow;
    }
}
