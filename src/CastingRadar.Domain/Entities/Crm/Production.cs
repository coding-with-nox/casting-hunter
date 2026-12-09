namespace CastingRadar.Domain.Entities;

public class Production
{
    public Guid Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string? AlternativeTitle { get; private set; }
    public string? Company { get; private set; }
    public string? Author { get; private set; }
    public string? Director { get; private set; }
    /// <summary>Interpreti (testo libero).</summary>
    public string? Cast { get; private set; }
    public string? ShortDescription { get; private set; }
    public string? Synopsis { get; private set; }
    public int? DurationMinutes { get; private set; }
    public string? Genre { get; private set; }
    /// <summary>Stato configurabile (appsettings Crm:ProductionStatuses), salvato come stringa.</summary>
    public string Status { get; private set; } = string.Empty;
    public string? InternalNotes { get; private set; }
    public string? OwnerId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private Production() { }

    public static Production Create(
        string title, string status, string? company = null, string? author = null, string? director = null,
        string? cast = null, string? alternativeTitle = null, string? shortDescription = null,
        string? synopsis = null, int? durationMinutes = null, string? genre = null,
        string? internalNotes = null, string? ownerId = null, Guid? id = null)
    {
        var p = new Production
        {
            Id = id ?? Guid.NewGuid(),
            OwnerId = CrmText.Norm(ownerId),
            CreatedAt = DateTime.UtcNow,
        };
        p.Update(title, status, company, author, director, cast, alternativeTitle, shortDescription,
            synopsis, durationMinutes, genre, internalNotes);
        return p;
    }

    public void Update(
        string title, string status, string? company, string? author, string? director, string? cast,
        string? alternativeTitle, string? shortDescription, string? synopsis, int? durationMinutes,
        string? genre, string? internalNotes)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new DomainValidationException("Il titolo e' obbligatorio.");
        if (string.IsNullOrWhiteSpace(status)) throw new DomainValidationException("Lo stato e' obbligatorio.");
        if (durationMinutes is < 0) throw new DomainValidationException("Durata non valida.");
        Title = title.Trim();
        Status = status.Trim();
        Company = CrmText.Norm(company);
        Author = CrmText.Norm(author);
        Director = CrmText.Norm(director);
        Cast = CrmText.Norm(cast);
        AlternativeTitle = CrmText.Norm(alternativeTitle);
        ShortDescription = CrmText.Norm(shortDescription);
        Synopsis = CrmText.Norm(synopsis);
        DurationMinutes = durationMinutes;
        Genre = CrmText.Norm(genre);
        InternalNotes = CrmText.Norm(internalNotes);
        UpdatedAt = DateTime.UtcNow;
    }
}

internal static class CrmText
{
    public static string? Norm(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
