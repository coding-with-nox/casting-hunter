using CastingRadar.Application.Scheduling;
using CastingRadar.Infrastructure;
using CastingRadar.Worker;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("logs/worker-.log", rollingInterval: RollingInterval.Day)
    .CreateLogger();

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddSerilog();

var usePostgres = builder.Configuration.GetValue<bool>("UsePostgres");
builder.Services.AddInfrastructure(builder.Configuration, usePostgres);
builder.Services.AddSingleton<DataSourceScheduler>();
builder.Services.AddHostedService<DataSourceSchedulerService>();

// Transitorio: finche' i connettori legacy-casting/legacy-bando (WP-L1/WP-L2) non sono registrati, lo scheduler
// ignora quelle fonti. Il vecchio ScrapeJob (casting, ogni CastingRadar:ScrapingIntervalHours, deprecato) resta
// attivo di default per non fermare lo scraping; WP-L2 lo elimina. Disattivabile con Scheduler:LegacyScrapeJob=false.
if (builder.Configuration.GetValue("Scheduler:LegacyScrapeJob", true))
    builder.Services.AddHostedService<ScrapeJob>();

var host = builder.Build();

// Apply migrations on startup
await host.Services.MigrateAsync();
await host.Services.SeedDataSourcesAsync();

host.Run();
