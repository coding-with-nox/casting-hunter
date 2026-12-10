using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Entities;

/// <summary>Ingaggio / data dell'opportunita' (es. una stagione o una rassegna) con le sue repliche.</summary>
public class Engagement
{
    private readonly List<Replica> _replicas = [];

    public Guid Id { get; private set; }
    public Guid OpportunityId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string? Venue { get; private set; }
    public EngagementStatus Status { get; private set; }
    public string? Notes { get; private set; }
    public string? OwnerId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public IReadOnlyCollection<Replica> Replicas => _replicas;

    private Engagement() { }

    public static Engagement Create(Guid opportunityId, string title, string? venue, EngagementStatus status,
        string? notes, string? ownerId = null)
    {
        var e = new Engagement
        {
            Id = Guid.NewGuid(), OpportunityId = opportunityId, OwnerId = CrmText.Norm(ownerId), CreatedAt = DateTime.UtcNow,
        };
        e.Update(title, venue, status, notes);
        return e;
    }

    public void Update(string title, string? venue, EngagementStatus status, string? notes)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new DomainValidationException("Il titolo e' obbligatorio.");
        Title = title.Trim();
        Venue = CrmText.Norm(venue);
        Status = status;
        Notes = CrmText.Norm(notes);
        UpdatedAt = DateTime.UtcNow;
    }

    public Replica AddReplica(DateTime startsAt, DateTime? endsAt, string? location, string? notes,
        EngagementStatus? status = null, string? icsUid = null, string? ownerId = null)
    {
        var r = Replica.Create(Id, startsAt, endsAt, location, notes, status ?? Status, icsUid, ownerId);
        _replicas.Add(r);
        UpdatedAt = DateTime.UtcNow;
        return r;
    }

    public void UpdateReplica(Guid replicaId, DateTime startsAt, DateTime? endsAt, string? location, string? notes,
        EngagementStatus status)
    {
        var r = _replicas.FirstOrDefault(x => x.Id == replicaId)
            ?? throw new DomainValidationException("Replica non trovata.");
        r.Update(startsAt, endsAt, location, notes, status);
        UpdatedAt = DateTime.UtcNow;
    }

    public bool RemoveReplica(Guid replicaId)
    {
        var removed = _replicas.RemoveAll(x => x.Id == replicaId) > 0;
        if (removed) UpdatedAt = DateTime.UtcNow;
        return removed;
    }
}

/// <summary>Singola data/replica. <see cref="IcsUid"/> e' valorizzato per le date importate da .ics (dedup).</summary>
public class Replica
{
    public Guid Id { get; private set; }
    public Guid EngagementId { get; private set; }
    public DateTime StartsAt { get; private set; }
    public DateTime? EndsAt { get; private set; }
    public string? Location { get; private set; }
    public string? Notes { get; private set; }
    public EngagementStatus Status { get; private set; }
    /// <summary>UID iCalendar originale se importata; null se nata nell'app (si esporta come "{Id}@castingradar").</summary>
    public string? IcsUid { get; private set; }
    public string? OwnerId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private Replica() { }

    /// <summary>UID usato nell'export .ics.</summary>
    public string ExportUid => IcsUid ?? $"{Id}@castingradar";

    internal static Replica Create(Guid engagementId, DateTime startsAt, DateTime? endsAt, string? location,
        string? notes, EngagementStatus status, string? icsUid, string? ownerId)
    {
        var r = new Replica
        {
            Id = Guid.NewGuid(), EngagementId = engagementId, IcsUid = CrmText.Norm(icsUid),
            OwnerId = CrmText.Norm(ownerId), CreatedAt = DateTime.UtcNow,
        };
        r.Update(startsAt, endsAt, location, notes, status);
        return r;
    }

    internal void Update(DateTime startsAt, DateTime? endsAt, string? location, string? notes, EngagementStatus status)
    {
        var s = EconomicProposal.Utc(startsAt)!.Value;
        var e = EconomicProposal.Utc(endsAt);
        if (e is not null && e < s) throw new DomainValidationException("La fine non puo' precedere l'inizio.");
        StartsAt = s;
        EndsAt = e;
        Location = CrmText.Norm(location);
        Notes = CrmText.Norm(notes);
        Status = status;
        UpdatedAt = DateTime.UtcNow;
    }
}
