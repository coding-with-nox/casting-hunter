using System.Collections.Concurrent;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;

namespace CastingRadar.Api.Auth;

public enum AuthMode { None, ApiKey, Keycloak }

public sealed record AuthSettings(AuthMode Mode, string? ApiKey)
{
    public string ModeName => Mode switch { AuthMode.ApiKey => "apikey", AuthMode.Keycloak => "keycloak", _ => "none" };

    public static AuthSettings From(IConfiguration cfg)
    {
        if (cfg.GetValue<bool>("Keycloak:Enabled")) return new(AuthMode.Keycloak, null);
        var key = cfg["Auth:ApiKey"];
        return string.IsNullOrWhiteSpace(key) ? new(AuthMode.None, null) : new(AuthMode.ApiKey, key);
    }
}

/// <summary>Contatore dei 401 per IP: massimo 10 al minuto (anti brute force), oltre risponde 429.</summary>
public sealed class AuthFailureLimiter
{
    public const int MaxPerMinute = 10;
    private readonly ConcurrentDictionary<string, (DateTime WindowStart, int Count)> _hits = new();

    public bool IsBlocked(string ip)
    {
        if (!_hits.TryGetValue(ip, out var h)) return false;
        return DateTime.UtcNow - h.WindowStart < TimeSpan.FromMinutes(1) && h.Count >= MaxPerMinute;
    }

    public void RegisterFailure(string ip)
    {
        var now = DateTime.UtcNow;
        _hits.AddOrUpdate(ip, _ => (now, 1),
            (_, h) => now - h.WindowStart >= TimeSpan.FromMinutes(1) ? (now, 1) : (h.WindowStart, h.Count + 1));
        if (_hits.Count > 10_000)
            foreach (var kv in _hits.Where(k => now - k.Value.WindowStart >= TimeSpan.FromMinutes(1)).ToList())
                _hits.TryRemove(kv.Key, out _);
    }
}

public static class ApiAuth
{
    public const string WriterPolicy = "Writer";
    public const string AdminRole = "castingradar-admin";

    public static bool IsExempt(PathString path, string method)
    {
        if (!HttpMethods.IsGet(method) && !HttpMethods.IsHead(method)) return false;
        var p = path.Value?.TrimEnd('/') ?? "";
        return p.Equals("/api/health", StringComparison.OrdinalIgnoreCase)
            || p.Equals("/api/auth/status", StringComparison.OrdinalIgnoreCase)
            || (p.StartsWith("/api/calendar/feed/", StringComparison.OrdinalIgnoreCase)
                && p.EndsWith(".ics", StringComparison.OrdinalIgnoreCase));
    }

    public static bool KeyMatches(string? provided, string expected)
    {
        if (string.IsNullOrEmpty(provided)) return false;
        // Hash a lunghezza fissa: il confronto a tempo costante non rivela la lunghezza della chiave.
        return CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(provided)), SHA256.HashData(Encoding.UTF8.GetBytes(expected)));
    }

    public static string ClientIp(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    public static async Task Reject(HttpContext ctx, AuthFailureLimiter limiter)
    {
        limiter.RegisterFailure(ClientIp(ctx));
        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await ctx.Response.WriteAsJsonAsync(new { error = "unauthorized" });
    }

    /// <summary>Applica la policy "Writer" alle scritture (POST/PUT/DELETE/PATCH) del gruppo.</summary>
    public static RouteGroupBuilder RequireWriterOnWrites(this RouteGroupBuilder group)
    {
        ((IEndpointConventionBuilder)group).Add(b =>
        {
            var methods = b.Metadata.OfType<HttpMethodMetadata>().SelectMany(m => m.HttpMethods).ToList();
            if (methods.Any(m => !HttpMethods.IsGet(m) && !HttpMethods.IsHead(m) && !HttpMethods.IsOptions(m)))
                b.Metadata.Add(new AuthorizeAttribute(WriterPolicy));
        });
        return group;
    }
}

/// <summary>Con Keycloak serve il ruolo castingradar-admin; con chiave API (gia' verificata dal middleware) o senza auth passa.</summary>
public sealed class WriterRequirement : AuthorizationHandler<WriterRequirement>, IAuthorizationRequirement
{
    private readonly bool _keycloak;

    public WriterRequirement(bool keycloak) => _keycloak = keycloak;

    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, WriterRequirement requirement)
    {
        if (!_keycloak || HasAdminRole(context.User)) context.Succeed(requirement);
        return Task.CompletedTask;
    }

    private static bool HasAdminRole(ClaimsPrincipal user)
    {
        if (user.IsInRole(ApiAuth.AdminRole)) return true;
        if (user.HasClaim(c => (c.Type == "roles" || c.Type == "role") && c.Value == ApiAuth.AdminRole)) return true;
        foreach (var c in user.FindAll("realm_access"))
        {
            try
            {
                using var doc = JsonDocument.Parse(c.Value);
                if (doc.RootElement.TryGetProperty("roles", out var roles) && roles.ValueKind == JsonValueKind.Array
                    && roles.EnumerateArray().Any(r => r.GetString() == ApiAuth.AdminRole)) return true;
            }
            catch (JsonException) { /* claim non JSON: ignorato */ }
        }
        return false;
    }
}
