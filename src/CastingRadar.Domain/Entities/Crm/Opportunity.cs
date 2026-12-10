using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Entities;

public class Opportunity
{
    private readonly List<OpportunityStageChange> _stageChanges = [];
    private readonly List<OpportunityContact> _contacts = [];
    private readonly List<OpportunityActivity> _activities = [];

    public Guid Id { get; private set; }
    public Guid CampaignId { get; private set; }
    public Guid OrganizationId { get; private set; }
    public OpportunityStage Stage { get; private set; }
    public OpportunityPriority Priority { get; private set; }
    /// <summary>Probabilita' di chiusura 0-100 (facoltativa).</summary>
    public int? Probability { get; private set; }
    public decimal? ExpectedValue { get; private set; }
    public decimal? ExpectedCosts { get; private set; }
    public DateTime? FirstContactDate { get; private set; }
    public DateTime? LastContactDate { get; private set; }
    public string? NextAction { get; private set; }
    public DateTime? NextActionDate { get; private set; }
    public string? LossReason { get; private set; }
    public string? LeadSource { get; private set; }
    public string? Notes { get; private set; }
    public string? OwnerId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    /// <summary>Margine calcolato = valore previsto - costi previsti (null se manca il valore). Non persistito.</summary>
    public decimal? ExpectedMargin => ExpectedValue is null ? null : ExpectedValue.Value - (ExpectedCosts ?? 0m);

    public IReadOnlyCollection<OpportunityStageChange> StageChanges => _stageChanges;
    public IReadOnlyCollection<OpportunityContact> Contacts => _contacts;
    public IReadOnlyCollection<OpportunityActivity> Activities => _activities;

    private Opportunity() { }

    public static Opportunity Create(
        Guid campaignId, Guid organizationId, OpportunityPriority priority = OpportunityPriority.Media,
        int? probability = null, decimal? expectedValue = null, decimal? expectedCosts = null,
        string? nextAction = null, DateTime? nextActionDate = null, string? leadSource = null,
        string? notes = null, string? ownerId = null)
    {
        var o = new Opportunity
        {
            Id = Guid.NewGuid(),
            CampaignId = campaignId,
            OrganizationId = organizationId,
            Stage = OpportunityStage.DaQualificare,
            OwnerId = CrmText.Norm(ownerId),
            CreatedAt = DateTime.UtcNow,
        };
        o.Update(priority, probability, expectedValue, expectedCosts, null, null, nextAction, nextActionDate, leadSource, notes);
        o._stageChanges.Add(OpportunityStageChange.Create(o.Id, null, o.Stage, ownerId, "Creazione"));
        return o;
    }

    /// <summary>Aggiorna i campi della scheda. La fase si cambia solo con <see cref="ChangeStage"/>.</summary>
    public void Update(OpportunityPriority priority, int? probability, decimal? expectedValue, decimal? expectedCosts,
        DateTime? firstContactDate, DateTime? lastContactDate, string? nextAction, DateTime? nextActionDate,
        string? leadSource, string? notes)
    {
        if (probability is < 0 or > 100) throw new DomainValidationException("La probabilita' deve essere tra 0 e 100.");
        if (expectedValue is < 0 || expectedCosts is < 0) throw new DomainValidationException("Importi non validi.");
        Priority = priority;
        Probability = probability;
        ExpectedValue = expectedValue;
        ExpectedCosts = expectedCosts;
        FirstContactDate = Utc(firstContactDate) ?? FirstContactDate;
        LastContactDate = Utc(lastContactDate) ?? LastContactDate;
        NextAction = CrmText.Norm(nextAction);
        NextActionDate = Utc(nextActionDate);
        LeadSource = CrmText.Norm(leadSource);
        Notes = CrmText.Norm(notes);
        UpdatedAt = DateTime.UtcNow;
        SyncNextActivity();
    }

    /// <summary>
    /// Mantiene allineata la "prossima azione" con un'attivita' (IsNextAction): se il testo e' vuoto l'attivita'
    /// aperta viene annullata, altrimenti viene creata o aggiornata (titolo e scadenza).
    /// </summary>
    private void SyncNextActivity()
    {
        var open = _activities.FirstOrDefault(a => a.IsNextAction && a.Status is ActivityStatus.DaFare or ActivityStatus.InCorso);
        if (NextAction is null)
        {
            open?.Update(open.Type, open.Title, open.ActivityAt, open.DueAt, ActivityStatus.Annullata, open.Outcome, open.Notes);
            return;
        }
        if (open is null)
            _activities.Add(OpportunityActivity.Create(Id, ActivityType.Altro, NextAction, null, NextActionDate,
                ActivityStatus.DaFare, null, null, OwnerId, isNextAction: true));
        else
            open.Update(open.Type, NextAction, open.ActivityAt, NextActionDate, open.Status, open.Outcome, open.Notes);
    }

    /// <summary>Crea un'attivita' suggerita da una regola di follow-up (idempotente sulla chiave). Non invia mai nulla.</summary>
    public OpportunityActivity? AddSuggestedActivity(string suggestionKey, ActivityType type, string title, DateTime dueAt)
    {
        if (_activities.Any(a => a.SuggestionKey == suggestionKey)) return null;
        var a = OpportunityActivity.Create(Id, type, title, null, dueAt, ActivityStatus.DaFare, null, null, OwnerId,
            isSuggested: true, suggestionKey: suggestionKey);
        _activities.Add(a);
        UpdatedAt = DateTime.UtcNow;
        return a;
    }

    public void AcceptSuggestion(Guid activityId)
    {
        var a = _activities.FirstOrDefault(x => x.Id == activityId)
            ?? throw new DomainValidationException("Attivita' non trovata.");
        a.Accept();
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>Unico modo per cambiare fase: registra lo storico. "Perso" richiede il motivo di perdita.</summary>
    public OpportunityStageChange ChangeStage(OpportunityStage to, string? ownerId, string? note, string? lossReason = null)
    {
        if (to == Stage) throw new DomainValidationException("L'opportunita' e' gia' in questa fase.");
        if (to == OpportunityStage.Perso)
        {
            var reason = CrmText.Norm(lossReason) ?? LossReason;
            if (reason is null) throw new DomainValidationException("Il motivo di perdita e' obbligatorio per la fase 'Perso / non interessato'.");
            LossReason = reason;
        }
        var change = OpportunityStageChange.Create(Id, Stage, to, ownerId, note);
        Stage = to;
        _stageChanges.Add(change);
        UpdatedAt = DateTime.UtcNow;
        return change;
    }

    public void SetContact(Guid contactId, string? role)
    {
        var existing = _contacts.FirstOrDefault(c => c.ContactId == contactId);
        if (existing is null) _contacts.Add(OpportunityContact.Create(Id, contactId, role));
        else existing.SetRole(role);
        UpdatedAt = DateTime.UtcNow;
    }

    public void RemoveContact(Guid contactId) => _contacts.RemoveAll(c => c.ContactId == contactId);

    public OpportunityActivity AddActivity(ActivityType type, string title, DateTime? activityAt, DateTime? dueAt,
        ActivityStatus status, string? outcome, string? notes, string? ownerId)
    {
        var a = OpportunityActivity.Create(Id, type, title, activityAt, dueAt, status, outcome, notes, ownerId);
        _activities.Add(a);
        RegisterContact(a);
        return a;
    }

    public void UpdateActivity(Guid activityId, ActivityType type, string title, DateTime? activityAt,
        DateTime? dueAt, ActivityStatus status, string? outcome, string? notes)
    {
        var a = _activities.FirstOrDefault(x => x.Id == activityId)
            ?? throw new DomainValidationException("Attivita' non trovata.");
        a.Update(type, title, activityAt, dueAt, status, outcome, notes);
        if (a.IsNextAction)
        {
            // L'attivita' "prossima azione" e l'opportunita' restano coerenti.
            if (status is ActivityStatus.Completata or ActivityStatus.Annullata) { NextAction = null; NextActionDate = null; }
            else { NextAction = a.Title; NextActionDate = a.DueAt; }
        }
        RegisterContact(a);
    }

    /// <summary>
    /// Un'attivita' di tipo contatto aggiorna la data ultimo contatto (e primo, se vuota).
    /// Si ignorano le attivita' annullate, quelle solo pianificate (da fare senza data) e quelle nel futuro.
    /// </summary>
    private void RegisterContact(OpportunityActivity a)
    {
        UpdatedAt = DateTime.UtcNow;
        if (!OpportunityActivity.IsContactType(a.Type) || a.Status == ActivityStatus.Annullata) return;
        if (a.Status == ActivityStatus.DaFare && a.ActivityAt is null) return; // solo pianificata
        var when = a.ActivityAt ?? DateTime.UtcNow;
        if (when > DateTime.UtcNow) return;
        FirstContactDate ??= when;
        if (LastContactDate is null || when > LastContactDate) LastContactDate = when;
    }

    private static DateTime? Utc(DateTime? d) => d is null ? null : d.Value.Kind switch
    {
        DateTimeKind.Utc => d,
        DateTimeKind.Local => d.Value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(d.Value, DateTimeKind.Utc),
    };
}
