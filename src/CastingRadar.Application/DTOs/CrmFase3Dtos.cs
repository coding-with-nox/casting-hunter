namespace CastingRadar.Application.DTOs;

// Contratto CRM Fase 3. Vedi docs/analysis/crm-fase3-api.md.

// -- Impostazioni > Distribuzione --------------------------------------------------
public record FollowUpSettingsDto(bool Enabled, string Cron, string TimeZone, int FirstReminderDays, int SecondReminderDays);

public record DistributionSettingsDto(FollowUpSettingsDto FollowUp, IReadOnlyList<string> LossReasons);

/// <summary>Stessa forma della risposta (PUT sostituisce tutto).</summary>
public record DistributionSettingsRequest(FollowUpSettingsDto FollowUp, List<string> LossReasons);

// -- Prossimo passo ----------------------------------------------------------------
/// <summary>Date come "yyyy-MM-dd" (giorno locale nel fuso Crm:TimeZone). suggestedDate = from + minBusinessDays giorni lavorativi.</summary>
public record NextStepSuggestionDto(
    string Step, DateOnly From, DateOnly SuggestedDate, DateOnly WindowStart, DateOnly WindowEnd,
    int MinBusinessDays, int MaxBusinessDays);

// -- Chiusura replica ----------------------------------------------------------------
/// <summary>Consuntivo della replica: tutti i campi facoltativi, nessun valore predefinito.</summary>
public record ReplicaActualsRequest(int? Attendance, decimal? Revenue, string? Notes);
