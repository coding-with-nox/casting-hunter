using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;

namespace CastingRadar.Api.Endpoints;

public sealed record CalendarFeedDto(bool Enabled, string? Url);

/// <summary>Feed calendario .ics protetto da link segreto: gestione (sotto /api/crm) e feed pubblico in sola lettura.</summary>
public static class CalendarFeedEndpoints
{
    private static string BaseUrl(HttpContext http, IConfiguration cfg)
    {
        var configured = cfg["App:PublicBaseUrl"];
        return string.IsNullOrWhiteSpace(configured)
            ? $"{http.Request.Scheme}://{http.Request.Host}"
            : configured.Trim().TrimEnd('/');
    }

    // -- /api/crm/settings/calendar-feed ---------------------------------------

    public static void MapCalendarFeedSettings(this RouteGroupBuilder g)
    {
        var s = g.MapGroup("/settings/calendar-feed");

        // L'URL completo non e' recuperabile: viene mostrato solo dalla rotazione.
        s.MapGet("", async (ICalendarFeedRepository repo, CancellationToken ct) =>
            Results.Ok(new CalendarFeedDto((await repo.GetAsync(ct))?.Enabled ?? false, null)));

        s.MapPost("/rotate", async (HttpContext http, IConfiguration cfg, ICalendarFeedRepository repo, CancellationToken ct) =>
        {
            var setting = await repo.GetAsync(ct);
            var isNew = setting is null;
            setting ??= CalendarFeedSetting.CreateDisabled();
            var token = setting.Rotate();
            if (isNew) await repo.AddAsync(setting, ct); else await repo.SaveAsync(ct);
            return Results.Ok(new CalendarFeedDto(true, $"{BaseUrl(http, cfg)}/api/calendar/feed/{token}.ics"));
        });

        s.MapDelete("", async (ICalendarFeedRepository repo, CancellationToken ct) =>
        {
            var setting = await repo.GetAsync(ct);
            if (setting is not null)
            {
                setting.Disable();
                await repo.SaveAsync(ct);
            }
            return Results.Ok(new CalendarFeedDto(false, null));
        });
    }

    // -- /api/calendar/feed/{token}.ics (pubblico) -----------------------------

    public static IEndpointRouteBuilder MapCalendarFeedEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/calendar/feed/{file}", async (string file, HttpContext http, ICalendarFeedRepository feed,
            IEngagementRepository repo, CancellationToken ct) =>
        {
            if (!file.EndsWith(".ics", StringComparison.OrdinalIgnoreCase)) return Results.NotFound();
            // Il token e' nell'URL: niente cache condivise ne' Referer verso terzi.
            http.Response.Headers.CacheControl = "no-store, private";
            http.Response.Headers["Referrer-Policy"] = "no-referrer";
            var token = file[..^4];
            var setting = await feed.GetAsync(ct);
            if (setting is null || !setting.Matches(token)) return Results.NotFound();

            var (f, t, _) = CrmFase2Endpoints.Range(null, null, 30, 400);
            var list = await repo.GetReplicasInRangeAsync(f, t, true, ct);
            return CrmFase2Endpoints.IcsResult(list.Select(CrmFase2Endpoints.ToIcs), "CastingRadar", "castingradar.ics");
        }).RequireRateLimiting("calendar-feed");
        return app;
    }
}
