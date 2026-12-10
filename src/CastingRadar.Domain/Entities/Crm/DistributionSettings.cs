namespace CastingRadar.Domain.Entities;

/// <summary>
/// Impostazioni "Distribuzione" persistite (riga singola): pianificazione del follow-up settimanale e motivi di perdita.
/// Se la riga non esiste si usa la configurazione "Crm" di appsettings come valore di riserva.
/// </summary>
public class DistributionSettings
{
    public Guid Id { get; private set; }
    public bool FollowUpEnabled { get; private set; }
    /// <summary>Cron standard a 5 campi, valutato nel fuso <see cref="TimeZone"/>.</summary>
    public string Cron { get; private set; } = string.Empty;
    public string TimeZone { get; private set; } = string.Empty;
    public int FirstReminderDays { get; private set; }
    public int SecondReminderDays { get; private set; }
    public List<string> LossReasons { get; private set; } = [];
    public string? OwnerId { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private DistributionSettings() { }

    public static DistributionSettings Create(bool enabled, string cron, string timeZone, int firstDays, int secondDays,
        IEnumerable<string> lossReasons, string? ownerId = null)
    {
        var s = new DistributionSettings { Id = Guid.NewGuid(), OwnerId = CrmText.Norm(ownerId) };
        s.Update(enabled, cron, timeZone, firstDays, secondDays, lossReasons);
        return s;
    }

    public void Update(bool enabled, string cron, string timeZone, int firstDays, int secondDays, IEnumerable<string> lossReasons)
    {
        FollowUpEnabled = enabled;
        Cron = cron.Trim();
        TimeZone = timeZone.Trim();
        FirstReminderDays = firstDays;
        SecondReminderDays = secondDays;
        LossReasons = lossReasons.Select(r => r.Trim()).ToList();
        UpdatedAt = DateTime.UtcNow;
    }
}
