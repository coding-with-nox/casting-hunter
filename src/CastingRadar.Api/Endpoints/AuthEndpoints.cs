using CastingRadar.Api.Auth;

namespace CastingRadar.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/auth/status", (AuthSettings auth) => Results.Ok(new { mode = auth.ModeName }));
        app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
        return app;
    }
}
