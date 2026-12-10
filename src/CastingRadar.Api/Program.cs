using CastingRadar.Api.Auth;
using CastingRadar.Api.Endpoints;
using Microsoft.AspNetCore.Authorization;
using CastingRadar.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Serilog;
using System.Threading.RateLimiting;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("logs/api-.log", rollingInterval: RollingInterval.Day)
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();

builder.Services.AddEndpointsApiExplorer();

var usePostgres = builder.Configuration.GetValue<bool>("UsePostgres");
builder.Services.AddInfrastructure(builder.Configuration, usePostgres);

// CORS: restrict to known origins (not wildcard)
var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173", "http://localhost:5050"];

builder.Services.AddCors(opt =>
    opt.AddDefaultPolicy(policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .WithMethods("GET", "POST", "PUT", "DELETE")
              .WithExposedHeaders("X-Excluded-Count")));

// Rate limiting: protect heavy endpoints from abuse
builder.Services.AddRateLimiter(options =>
{
    // Scrape-all: max 3 requests per 10 minutes per IP
    options.AddFixedWindowLimiter("scrape", cfg =>
    {
        cfg.PermitLimit = 3;
        cfg.Window = TimeSpan.FromMinutes(10);
        cfg.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        cfg.QueueLimit = 0;
    });

    // General API: 60 req/min per IP
    options.AddFixedWindowLimiter("api", cfg =>
    {
        cfg.PermitLimit = 60;
        cfg.Window = TimeSpan.FromMinutes(1);
        cfg.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        cfg.QueueLimit = 5;
    });

    // Run manuale di una fonte (POST /api/sources/{id}/run): 10 ogni 10 minuti
    options.AddFixedWindowLimiter("source-run", cfg =>
    {
        cfg.PermitLimit = 10;
        cfg.Window = TimeSpan.FromMinutes(10);
        cfg.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        cfg.QueueLimit = 0;
    });

    // Feed calendario pubblico: 30 richieste al minuto per IP
    options.AddPolicy("calendar-feed", http => RateLimitPartition.GetFixedWindowLimiter(
        ApiAuth.ClientIp(http), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 30,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        }));

    options.RejectionStatusCode = 429;
    // Corpo leggibile dalla UI (Toast)
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.StatusCode = 429;
        await context.HttpContext.Response.WriteAsJsonAsync(
            new { message = "Troppe richieste: riprova tra qualche minuto" }, token);
    };
});

var keycloakSection = builder.Configuration.GetSection("Keycloak");
var keycloakEnabled = keycloakSection.GetValue<bool>("Enabled");

// Risolto in modo lazy: la configurazione finale (anche quella degli host di test) e' nota solo dopo Build().
builder.Services.AddSingleton(sp => AuthSettings.From(sp.GetRequiredService<IConfiguration>()));
builder.Services.AddSingleton<AuthFailureLimiter>();

if (keycloakEnabled)
{
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.Authority = keycloakSection["Authority"];
            options.Audience = keycloakSection["Audience"];
            options.RequireHttpsMetadata = keycloakSection.GetValue<bool>("RequireHttps", false);
        });
}
builder.Services.AddAuthorization(o =>
    o.AddPolicy(ApiAuth.WriterPolicy, p => p.AddRequirements(new WriterRequirement(keycloakEnabled))));

builder.Services.AddHealthChecks();

var app = builder.Build();
var authSettings = app.Services.GetRequiredService<AuthSettings>();

// Apply migrations
await app.Services.MigrateAsync();
// Righe DataSource mancanti (connettori e scraper casting legacy)
await app.Services.SeedDataSourcesAsync();

// Reverse proxy: X-Forwarded-* accettati solo da proxy/reti configurati (altrimenti nessun cambio).
var knownProxies = app.Configuration.GetSection("Network:KnownProxies").Get<string[]>() ?? [];
var knownNetworks = app.Configuration.GetSection("Network:KnownNetworks").Get<string[]>() ?? [];
if (knownProxies.Length > 0 || knownNetworks.Length > 0)
{
    var fwd = new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
    };
    fwd.KnownProxies.Clear();
    fwd.KnownIPNetworks.Clear();
    foreach (var ip in knownProxies) fwd.KnownProxies.Add(System.Net.IPAddress.Parse(ip.Trim()));
    foreach (var cidr in knownNetworks) fwd.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(cidr.Trim()));
    app.UseForwardedHeaders(fwd);
}

// Security headers middleware
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Content-Security-Policy"] =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self'";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    // Remove server fingerprinting header
    headers.Remove("Server");
    await next();
});

app.UseCors();
app.UseRateLimiter();
app.UseStaticFiles();

if (authSettings.Mode == AuthMode.None)
{
    app.Logger.LogWarning("Autenticazione DISATTIVATA: ne' Auth:ApiKey ne' Keycloak configurati, le API sono aperte.");
    if (!app.Environment.IsDevelopment())
        app.Logger.LogCritical("Autenticazione disattivata in ambiente {Env}: configurare Auth__ApiKey o Keycloak.",
            app.Environment.EnvironmentName);
}

if (keycloakEnabled) app.UseAuthentication();

app.Use(async (ctx, next) =>
{
    if (authSettings.Mode == AuthMode.None || !ctx.Request.Path.StartsWithSegments("/api")
        || ApiAuth.IsExempt(ctx.Request.Path, ctx.Request.Method)
        || HttpMethods.IsOptions(ctx.Request.Method))
    {
        await next();
        return;
    }
    var limiter = ctx.RequestServices.GetRequiredService<AuthFailureLimiter>();
    if (limiter.IsBlocked(ApiAuth.ClientIp(ctx)))
    {
        ctx.Response.StatusCode = 429;
        ctx.Response.Headers.RetryAfter = "60";
        await ctx.Response.WriteAsJsonAsync(new { error = "too_many_requests" });
        return;
    }
    var ok = authSettings.Mode == AuthMode.ApiKey
        ? ApiAuth.KeyMatches(ctx.Request.Headers["X-Api-Key"].FirstOrDefault(), authSettings.ApiKey!)
        : ctx.User.Identity?.IsAuthenticated ?? false;
    if (!ok)
    {
        await ApiAuth.Reject(ctx, limiter);
        return;
    }
    await next();
});

app.UseAuthorization();

// API endpoints (general rate limit)
app.MapCastingEndpoints();
app.MapBandiEndpoints();
app.MapTagsEndpoints();
app.MapTeatroEndpoints();
app.MapSourceEndpoints();
app.MapDataSourceEndpoints();
app.MapProfileEndpoints();
app.MapStatsEndpoints();
app.MapCrmEndpoints();
app.MapAuthEndpoints();
app.MapCalendarFeedEndpoints();
// --- connector endpoints ---
app.MapCallRicorrentiEndpoints();   // WP10
// --- fine connector endpoints ---
app.MapHealthChecks("/health");

// SPA fallback
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program { }
