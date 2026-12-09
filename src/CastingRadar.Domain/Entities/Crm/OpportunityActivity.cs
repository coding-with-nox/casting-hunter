using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Entities;

public class OpportunityActivity
{
    public Guid Id { get; private set; }
    public Guid OpportunityId { get; private set; }
    public ActivityType Type { get; private set; }
    public string Title { get; private set; } = string.Empty;
    /// <summary>Data e ora dell'attività.</summary>
    public DateTime? ActivityAt { get; private set; }
    public DateTime? DueAt { get; private set; }
    public ActivityStatus Status { get; private set; }
    public string? Outcome { get; private set; }
    public string? Notes { get; private set; }
    public string? OwnerId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private OpportunityActivity() { }

    /// <summary>Tipi che contano come "contatto" con l'interlocutore.</summary>
    public static bool IsContactType(ActivityType t) => t is
        ActivityType.EmailIniziale or ActivityType.Telefonata or ActivityType.MessaggioSocial or
        ActivityType.FollowUp or ActivityType.InvioDossier or ActivityType.InvioTrailerVideo or
        ActivityType.Incontro or ActivityType.InvioPropostaEconomica or ActivityType.Negoziazione or
        ActivityType.CandidaturaBando or ActivityType.ConfermaData;

    internal static OpportunityActivity Create(Guid opportunityId, ActivityType type, string title,
        DateTime? activityAt, DateTime? dueAt, ActivityStatus status, string? outcome, string? notes, string? ownerId)
    {
        var a = new OpportunityActivity
        {
            Id = Guid.NewGuid(), OpportunityId = opportunityId, OwnerId = CrmText.Norm(ownerId),
            CreatedAt = DateTime.UtcNow,
        };
        a.Update(type, title, activityAt, dueAt, status, outcome, notes);
        return a;
    }

    internal void Update(ActivityType type, string title, DateTime? activityAt, DateTime? dueAt,
        ActivityStatus status, string? outcome, string? notes)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new DomainValidationException("Il titolo e' obbligatorio.");
        Type = type;
        Title = title.Trim();
        ActivityAt = Utc(activityAt);
        DueAt = Utc(dueAt);
        Status = status;
        Outcome = CrmText.Norm(outcome);
        Notes = CrmText.Norm(notes);
        UpdatedAt = DateTime.UtcNow;
    }

    private static DateTime? Utc(DateTime? d) => d is null ? null : d.Value.Kind switch
    {
        DateTimeKind.Utc => d,
        DateTimeKind.Local => d.Value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(d.Value, DateTimeKind.Utc),
    };
}
