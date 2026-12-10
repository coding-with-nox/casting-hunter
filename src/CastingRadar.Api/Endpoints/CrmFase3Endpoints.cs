using System.Security.Claims;
using CastingRadar.Application.Crm;
using CastingRadar.Application.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace CastingRadar.Api.Endpoints;

/// <summary>CRM Fase 3: impostazioni Distribuzione e suggerimento della data del prossimo passo. Sotto /api/crm (Writer sulle scritture).</summary>
public static class CrmFase3Endpoints
{
    private static string? CurrentUser(HttpContext ctx) =>
        ctx.User.FindFirst("sub")?.Value ?? ctx.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    public static void MapCrmFase3(this RouteGroupBuilder g)
    {
        var s = g.MapGroup("/settings/distribuzione");

        s.MapGet("", async (DistributionSettingsService svc, CancellationToken ct) => Results.Ok(await svc.GetAsync(ct)));

        s.MapPut("", async ([FromBody] DistributionSettingsRequest? r, HttpContext http, DistributionSettingsService svc,
            CancellationToken ct) =>
        {
            if (DistributionSettingsService.Validate(r) is { } err) return Results.BadRequest(new { error = err });
            return Results.Ok(await svc.SaveAsync(r!, CurrentUser(http), ct));
        });

        // GET /next-step?step=FollowUp1|FollowUp2&from=yyyy-MM-dd : data suggerita in giorni lavorativi (lun-ven, festivi
        // italiani esclusi). from = oggi nel fuso Crm:TimeZone se omesso. Finestre min-max da Crm:NextStep:Steps.
        g.MapGet("/next-step", (string? step, DateOnly? from, IOptions<CrmOptions> opt, TimeProvider clock) =>
        {
            var steps = opt.Value.NextStep.Steps;
            if (string.IsNullOrWhiteSpace(step) || !steps.TryGetValue(step.Trim(), out var w))
                return Results.BadRequest(new { error = $"step non valido. Valori ammessi: {string.Join(", ", steps.Keys)}." });
            var tz = CrmTime.Resolve(opt.Value.TimeZone);
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(clock.GetUtcNow().UtcDateTime, tz));
            if (from is { } f && (f < today.AddYears(-5) || f > today.AddYears(5)))
                return Results.BadRequest(new { error = "from deve essere compreso tra 5 anni fa e 5 anni da oggi." });
            var start = from ?? today;
            var min = Math.Max(0, w.Min);
            var max = Math.Max(min, w.Max);
            var key = steps.Keys.First(k => string.Equals(k, step.Trim(), StringComparison.OrdinalIgnoreCase));
            return Results.Ok(new NextStepSuggestionDto(key, start, BusinessDays.Add(start, min), BusinessDays.Add(start, min),
                BusinessDays.Add(start, max), min, max));
        });
    }
}
