using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CastingRadar.Application.Crm;

/// <summary>
/// Applica il follow-up: (1) regole "al cambio fase" (Crm:FollowUp:Rules); (2) solleciti senza risposta: dopo
/// <c>FirstReminderDays</c> giorni in una fase di attesa si suggerisce il primo sollecito, dopo <c>SecondReminderDays</c>
/// il secondo promemoria (default 7 e 14). Crea solo attivita' SUGGERITE (DaFare, IsSuggested): non invia mai email.
/// Idempotente: la chiave "{regola}:{id del cambio fase}" impedisce di ricreare lo stesso suggerimento.
/// Il Worker lo esegue secondo la pianificazione persistita (default lunedi' 08:00 Europe/Rome).
/// </summary>
public class FollowUpEngine(IOpportunityRepository opportunities, ICrmOrganizationRepository organizations,
    DistributionSettingsService settings, IOptions<CrmOptions> options, TimeProvider clock, ILogger<FollowUpEngine> logger)
{
    /// <summary>Fasi in cui si attende una risposta del referente.</summary>
    private static readonly OpportunityStage[] WaitingStages =
        [OpportunityStage.PrimoContattoEffettuato, OpportunityStage.InAttesaDiRisposta, OpportunityStage.PropostaInviata];

    public async Task<int> RunAsync(CancellationToken ct)
    {
        var cfg = (await settings.GetAsync(ct)).FollowUp;
        if (!cfg.Enabled) return 0;

        var now = clock.GetUtcNow().UtcDateTime;
        var rules = options.Value.FollowUp.Rules
            .Where(r => !string.IsNullOrWhiteSpace(r.Key)
                && string.Equals(r.Trigger, "StageChange", StringComparison.OrdinalIgnoreCase)
                && Enum.TryParse<OpportunityStage>(r.Stage, out _)
                && Enum.TryParse<ActivityType>(r.ActivityType, out _))
            .ToList();

        var opps = await opportunities.GetOpenForRulesAsync(ct);
        if (opps.Count == 0) return 0;
        var names = (await organizations.GetAllAsync(ct)).ToDictionary(o => o.Id, o => o.Name);

        var created = 0;
        foreach (var opp in opps)
        {
            var org = names.GetValueOrDefault(opp.OrganizationId) ?? "l'organizzazione";

            foreach (var rule in rules)
            {
                var stage = Enum.Parse<OpportunityStage>(rule.Stage);
                if (opp.Stage != stage) continue;
                var entry = opp.StageChanges.Where(c => c.ToStage == stage).OrderByDescending(c => c.ChangedAt).FirstOrDefault();
                if (entry is null) continue;
                var due = entry.ChangedAt.AddDays(Math.Max(0, rule.DueInDays));
                var title = rule.Title.Replace("{organizzazione}", org, StringComparison.OrdinalIgnoreCase);
                if (string.IsNullOrWhiteSpace(title)) title = "Follow-up";
                if (opp.AddSuggestedActivity($"{rule.Key}:{entry.Id}", Enum.Parse<ActivityType>(rule.ActivityType), title, due) is not null)
                    created++;
            }

            if (!WaitingStages.Contains(opp.Stage)) continue;
            var waiting = opp.StageChanges.Where(c => c.ToStage == opp.Stage).OrderByDescending(c => c.ChangedAt).FirstOrDefault();
            if (waiting is null) continue;
            var days = (now - waiting.ChangedAt).TotalDays;
            if (days >= cfg.SecondReminderDays)
            {
                if (opp.AddSuggestedActivity($"reminder2:{waiting.Id}", ActivityType.FollowUp,
                        $"Secondo promemoria a {org}: nessuna risposta da {cfg.SecondReminderDays} giorni", now) is not null)
                    created++;
            }
            else if (days >= cfg.FirstReminderDays)
            {
                if (opp.AddSuggestedActivity($"reminder1:{waiting.Id}", ActivityType.FollowUp,
                        $"Follow-up a {org}: nessuna risposta da {cfg.FirstReminderDays} giorni", now) is not null)
                    created++;
            }
        }

        if (created > 0)
        {
            await opportunities.SaveAsync(ct);
            logger.LogInformation("Follow-up: create {Count} attivita' suggerite", created);
        }
        return created;
    }
}
