using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CastingRadar.Application.Crm;

/// <summary>
/// Applica le regole di follow-up configurate (Crm:FollowUp:Rules): al cambio fase e dopo N giorni senza risposta
/// crea un'attivita' SUGGERITA (stato DaFare, flag IsSuggested). Non invia mai email ne' altro: l'utente decide.
/// E' idempotente: la chiave "{regola}:{id del cambio fase}" impedisce di ricreare lo stesso suggerimento.
/// </summary>
public class FollowUpEngine(IOpportunityRepository opportunities, ICrmOrganizationRepository organizations,
    IOptions<CrmOptions> options, TimeProvider clock, ILogger<FollowUpEngine> logger)
{
    public async Task<int> RunAsync(CancellationToken ct)
    {
        var cfg = options.Value.FollowUp;
        if (!cfg.Enabled || cfg.Rules.Count == 0) return 0;

        var now = clock.GetUtcNow().UtcDateTime;
        var rules = cfg.Rules
            .Where(r => !string.IsNullOrWhiteSpace(r.Key)
                && Enum.TryParse<OpportunityStage>(r.Stage, out _)
                && Enum.TryParse<ActivityType>(r.ActivityType, out _))
            .ToList();
        if (rules.Count == 0) return 0;

        var opps = await opportunities.GetOpenForRulesAsync(ct);
        if (opps.Count == 0) return 0;
        var names = (await organizations.GetAllAsync(ct)).ToDictionary(o => o.Id, o => o.Name);

        var created = 0;
        foreach (var opp in opps)
        {
            foreach (var rule in rules)
            {
                var stage = Enum.Parse<OpportunityStage>(rule.Stage);
                if (opp.Stage != stage) continue;
                var entry = opp.StageChanges.Where(c => c.ToStage == stage).OrderByDescending(c => c.ChangedAt).FirstOrDefault();
                if (entry is null) continue;

                DateTime due;
                if (string.Equals(rule.Trigger, "StageChange", StringComparison.OrdinalIgnoreCase))
                    due = entry.ChangedAt.AddDays(Math.Max(0, rule.DueInDays));
                else if (string.Equals(rule.Trigger, "NoResponse", StringComparison.OrdinalIgnoreCase))
                {
                    if (now < entry.ChangedAt.AddDays(Math.Max(1, rule.AfterDays))) continue;
                    due = now.AddDays(Math.Max(0, rule.DueInDays));
                }
                else continue;

                var title = rule.Title.Replace("{organizzazione}", names.GetValueOrDefault(opp.OrganizationId) ?? "l'organizzazione",
                    StringComparison.OrdinalIgnoreCase);
                if (string.IsNullOrWhiteSpace(title)) title = "Follow-up";
                var added = opp.AddSuggestedActivity($"{rule.Key}:{entry.Id}", Enum.Parse<ActivityType>(rule.ActivityType), title, due);
                if (added is not null) created++;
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
