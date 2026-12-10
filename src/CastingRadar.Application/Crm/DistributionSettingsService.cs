using CastingRadar.Application.DTOs;
using CastingRadar.Application.Interfaces;
using CastingRadar.Application.Scheduling;
using CastingRadar.Domain.Entities;
using Microsoft.Extensions.Options;

namespace CastingRadar.Application.Crm;

/// <summary>
/// Impostazioni Distribuzione: legge la riga persistita, con fallback su <c>Crm:FollowUp</c> e <c>Crm:LossReasons</c>;
/// valida e salva. E' l'unica fonte per Worker (pianificazione) e Api (motivi di perdita ammessi).
/// </summary>
public class DistributionSettingsService(IDistributionSettingsRepository repo, IOptions<CrmOptions> options)
{
    public const int MaxReasonLength = 200;
    public const int MaxLossReasons = 50;

    public async Task<DistributionSettingsDto> GetAsync(CancellationToken ct = default)
    {
        var row = await repo.GetAsync(ct);
        if (row is not null)
            return new DistributionSettingsDto(
                new FollowUpSettingsDto(row.FollowUpEnabled, row.Cron, row.TimeZone, row.FirstReminderDays, row.SecondReminderDays),
                row.LossReasons.ToList());
        var o = options.Value;
        var f = o.FollowUp;
        return new DistributionSettingsDto(
            new FollowUpSettingsDto(f.Enabled, f.Cron, f.TimeZone, f.FirstReminderDays, f.SecondReminderDays),
            o.LossReasons.Where(r => !string.IsNullOrWhiteSpace(r)).Select(r => r.Trim()).ToList());
    }

    public async Task<IReadOnlyList<string>> GetLossReasonsAsync(CancellationToken ct = default) =>
        (await GetAsync(ct)).LossReasons;

    /// <summary>Errore di validazione in italiano, oppure null se le impostazioni sono valide.</summary>
    public static string? Validate(DistributionSettingsRequest? r)
    {
        if (r?.FollowUp is null) return "followUp e' obbligatorio.";
        if (r.LossReasons is null) return "lossReasons e' obbligatorio.";
        var f = r.FollowUp;
        if (!NextRunCalculator.IsValidCron(f.Cron))
            return "Cron non valido: usa 5 campi (minuto ora giorno mese giorno-settimana), es. \"0 8 * * 1\".";
        if (string.IsNullOrWhiteSpace(f.TimeZone) || !TryFindZone(f.TimeZone.Trim()))
            return "Fuso orario non valido (es. Europe/Rome).";
        if (f.FirstReminderDays <= 0) return "I giorni del primo promemoria devono essere maggiori di zero.";
        if (f.SecondReminderDays <= 0) return "I giorni del secondo promemoria devono essere maggiori di zero.";
        if (f.SecondReminderDays <= f.FirstReminderDays)
            return "Il secondo promemoria deve venire dopo il primo (giorni maggiori).";
        if (r.LossReasons.Count > MaxLossReasons) return $"Al massimo {MaxLossReasons} motivi di perdita.";
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var reason in r.LossReasons)
        {
            var t = reason?.Trim();
            if (string.IsNullOrEmpty(t)) return "I motivi di perdita non possono essere vuoti.";
            if (t.Length > MaxReasonLength) return $"Un motivo di perdita non puo' superare {MaxReasonLength} caratteri.";
            if (!seen.Add(t)) return $"Motivo di perdita duplicato: \"{t}\".";
        }
        return null;
    }

    public async Task<DistributionSettingsDto> SaveAsync(DistributionSettingsRequest r, string? ownerId, CancellationToken ct = default)
    {
        if (Validate(r) is { } err) throw new ArgumentException(err);
        var f = r.FollowUp;
        var row = await repo.GetAsync(ct);
        if (row is null)
            await repo.AddAsync(DistributionSettings.Create(f.Enabled, f.Cron, f.TimeZone, f.FirstReminderDays,
                f.SecondReminderDays, r.LossReasons, ownerId), ct);
        else
        {
            row.Update(f.Enabled, f.Cron, f.TimeZone, f.FirstReminderDays, f.SecondReminderDays, r.LossReasons);
            await repo.SaveAsync(ct);
        }
        return await GetAsync(ct);
    }

    /// <summary>Se la lista dei motivi e' non vuota, il motivo deve esserne un elemento (senza distinguere maiuscole). Restituisce il testo canonico.</summary>
    public async Task<(string? Canonical, string? Error)> CheckLossReasonAsync(string? reason, CancellationToken ct = default)
    {
        var t = reason?.Trim();
        if (string.IsNullOrEmpty(t)) return (null, null);
        var list = await GetLossReasonsAsync(ct);
        if (list.Count == 0) return (t, null);
        var match = list.FirstOrDefault(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase));
        return match is null
            ? (null, $"Motivo di perdita non ammesso. Valori ammessi: {string.Join(", ", list)}.")
            : (match, null);
    }

    private static bool TryFindZone(string id)
    {
        try { TimeZoneInfo.FindSystemTimeZoneById(id); return true; }
        catch (Exception) { return false; }
    }
}
