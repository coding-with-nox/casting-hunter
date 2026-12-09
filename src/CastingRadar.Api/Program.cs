using CastingRadar.Api.Endpoints;
using CastingRadar.Infrastructure;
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
builder.Services.Configure<CastingRadar.Application.Crm.CrmOptions>(builder.Configuration.GetSection(CastingRadar.Application.Crm.CrmOptions.SectionName));

var usePostgres = builder.Configuration.GetValue<bool>("UsePostgres");
builder.Services.AddInfrastructure(builder.Configuration, usePostgres);

// CORS: restrict to known origins (not wildcard)
var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173", "http://localhost:5050"];

builder.Services.AddCors(opt =>
    opt.AddDefaultPolicy(policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .WithMethods("GET", "POST", "PUT", "DELETE")));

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

if (keycloakEnabled)
{
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.Authority = keycloakSection["Authority"];
            options.Audience = keycloakSection["Audience"];
            options.RequireHttpsMetadata = keycloakSection.GetValue<bool>("RequireHttps", false);
        });
    builder.Services.AddAuthorization();
}

builder.Services.AddHealthChecks();

var app = builder.Build();

// Apply migrations
await app.Services.MigrateAsync();
// Righe DataSource mancanti (connettori e scraper casting legacy)
await app.Services.SeedDataSourcesAsync();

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

if (keycloakEnabled)
{
    app.UseAuthentication();
    app.UseAuthorization();
    // Require auth on all /api routes
    app.Use(async (ctx, next) =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api") && !(ctx.User.Identity?.IsAuthenticated ?? false))
        {
            ctx.Response.StatusCode = 401;
            await ctx.Response.WriteAsync("Unauthorized");
            return;
        }
        await next();
    });
}

// API endpoints (general rate limit)
app.MapCastingEndpoints();
app.MapBandiEndpoints();
app.MapTeatroEndpoints();
app.MapSourceEndpoints();
app.MapDataSourceEndpoints();
app.MapProfileEndpoints();
app.MapStatsEndpoints();
app.MapCrmEndpoints();
// --- connector endpoints (blocco riservato: i WP dei connettori aggiungono qui la propria riga) ---
// app.MapCallRicorrentiEndpoints();   // WP10
// --- fine connector endpoints ---
app.MapHealthChecks("/health");

// SPA fallback
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program { }
