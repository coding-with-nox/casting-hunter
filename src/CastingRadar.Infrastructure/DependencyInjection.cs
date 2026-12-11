using CastingRadar.Application.Connectors;
using CastingRadar.Application.Connectors.Runtime;
using CastingRadar.Application.Scheduling;
using CastingRadar.Application.Scoring;
using CastingRadar.Infrastructure.Http;
using CastingRadar.Application.Interfaces;
using CastingRadar.Application.UseCases.GetCastingCalls;
using CastingRadar.Application.UseCases.MarkAsApplied;
using CastingRadar.Application.UseCases.MarkAsFavorite;
using CastingRadar.Application.UseCases.ScrapeBandiPhaseOne;
using CastingRadar.Application.UseCases.ToggleHidden;
using CastingRadar.Application.UseCases.ScrapeAllSources;
using CastingRadar.Application.UseCases.UpdateUserProfile;
using CastingRadar.Infrastructure.Http;
using CastingRadar.Infrastructure.Notifications;
using CastingRadar.Infrastructure.Persistence;
using CastingRadar.Infrastructure.Persistence.Repositories;
using CastingRadar.Infrastructure.Scrapers;
using CastingRadar.Infrastructure.Scrapers.Bandi;
using CastingRadar.Infrastructure.Scrapers.InternationalSources;
using CastingRadar.Infrastructure.Scrapers.ItalianSources;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        bool usePostgres = false)
    {
        // Database
        // PendingModelChangesWarning: value comparers added after migration creation
        // don't affect the DB schema — suppress to avoid crash on startup.
        static void ConfigureWarnings(DbContextOptionsBuilder opt) =>
            opt.ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning));

        if (usePostgres)
        {
            services.AddDbContext<CastingRadarDbContext>(opt =>
            {
                opt.UseNpgsql(configuration.GetConnectionString("DefaultConnection"));
                ConfigureWarnings(opt);
            });
        }
        else
        {
            services.AddDbContext<CastingRadarDbContext>(opt =>
            {
                opt.UseSqlite(configuration.GetConnectionString("DefaultConnection") ?? "Data Source=castingradar.db");
                ConfigureWarnings(opt);
            });
        }

        // Repositories
        services.AddScoped<IBandoRepository, BandoRepository>();
        services.AddScoped<IBandoSourceRepository, BandoSourceRepository>();
        services.AddScoped<ISearchTagRepository, SearchTagRepository>();
        services.AddScoped<IBandoKeywordExclusionRepository, BandoKeywordExclusionRepository>();
        services.AddScoped<ITeatroContactRepository, TeatroContactRepository>();
        services.AddScoped<ITeatroContactScraper, TeatroContactScraper>();
        services.AddScoped<ICastingRepository, CastingRepository>();
        services.AddScoped<ISourceRepository, SourceRepository>();
        services.AddScoped<IUserProfileRepository, UserProfileRepository>();
        services.AddScoped<IDataSourceRepository, DataSourceRepository>();
        services.AddScoped<IDataSourceRunRepository, DataSourceRunRepository>();
        services.AddScoped<IPageChangeEventRepository, PageChangeEventRepository>();
        services.AddScoped<ICallRicorrenteRepository, CallRicorrenteRepository>();

        // CRM Distribuzione
        services.AddScoped<IProductionRepository, ProductionRepository>();
        services.AddScoped<ICampaignRepository, CampaignRepository>();
        services.AddScoped<ICrmOrganizationRepository, CrmOrganizationRepository>();
        services.AddScoped<ICrmContactRepository, CrmContactRepository>();
        services.AddScoped<IOpportunityRepository, OpportunityRepository>();
        services.AddScoped<IProposalRepository, ProposalRepository>();
        services.AddScoped<IEngagementRepository, EngagementRepository>();
        services.AddScoped<IMaterialRepository, MaterialRepository>();
        services.AddScoped<IEmailRepository, EmailRepository>();
        services.AddScoped<ICalendarFeedRepository, CalendarFeedRepository>();

        // CRM Fase 2: configurazione, follow-up, email (IMAP in sola lettura), report
        services.Configure<CastingRadar.Application.Crm.CrmOptions>(
            configuration.GetSection(CastingRadar.Application.Crm.CrmOptions.SectionName));
        var keysPath = configuration["DataProtection:KeysPath"]
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CastingRadar", "keys");
        Directory.CreateDirectory(keysPath);
        services.AddDataProtection()
            .SetApplicationName("CastingRadar") // stesso nome in Api e Worker: le chiavi sono condivise
            .PersistKeysToFileSystem(new DirectoryInfo(keysPath));
        services.AddScoped<CastingRadar.Application.Crm.IPasswordProtector, Email.DataProtectionPasswordProtector>();
        services.AddSingleton<CastingRadar.Application.Crm.IImapHostGuard, Email.ImapHostGuard>();
        services.AddSingleton<CastingRadar.Application.Crm.IMailboxReader, Email.MailKitMailboxReader>();
        services.AddScoped<CastingRadar.Application.Crm.EmailLinker>();
        services.AddScoped<CastingRadar.Application.Crm.EmailSyncService>();
        services.AddScoped<CastingRadar.Application.Crm.FollowUpEngine>();
        services.AddScoped<IDistributionSettingsRepository, DistributionSettingsRepository>();
        services.AddScoped<CastingRadar.Application.Crm.DistributionSettingsService>();
        services.AddScoped<CastingRadar.Application.Crm.CrmReportService>();

        // File caricati (allegati dei materiali): cartella da Storage:FilesPath, relativa al content root se non assoluta
        services.AddSingleton<IFileStorage>(sp =>
        {
            var configured = configuration["Storage:FilesPath"];
            var root = sp.GetService<Microsoft.Extensions.Hosting.IHostEnvironment>()?.ContentRootPath
                ?? Directory.GetCurrentDirectory();
            var path = string.IsNullOrWhiteSpace(configured) ? Path.Combine("App_Data", "files") : configured;
            return new Storage.FileSystemFileStorage(Path.IsPathRooted(path) ? path : Path.Combine(root, path));
        });
        services.AddSingleton<CastingRadar.Application.Crm.IEmlBuilder, Email.MimeKitEmlBuilder>();

        // Notifications
        services.AddScoped<INotificationService, TelegramNotificationService>();

        // Configurazione runtime connettori
        var scraping = configuration.GetSection(ScrapingOptions.SectionName).Get<ScrapingOptions>() ?? new ScrapingOptions();
        services.AddSingleton(scraping);
        services.AddSingleton(configuration.GetSection(SchedulerOptions.SectionName).Get<SchedulerOptions>() ?? new SchedulerOptions());
        services.TryAddSingleton(TimeProvider.System);

        // HTTP clients: "Scraper" (legacy, con PoliteHttpHandler) e "Polite" (PoliteFetcher: redirect manuali)
        services.AddSingleton<HostThrottle>();
        services.AddSingleton<RobotsService>();
        services.AddTransient<PoliteHttpHandler>();
        services.AddScraperHttpClient("Scraper");
        services.AddHttpClient(RobotsService.ClientName, c => c.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(sp => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                AutomaticDecompression = System.Net.DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                ConnectCallback = PrivateAddressGuard.CreateConnectCallback(sp.GetRequiredService<ScrapingOptions>()),
            });
        services.AddSingleton<IPoliteFetcherFactory, PoliteFetcherFactory>();

        // Runtime connettori
        services.AddScoped<BandoIngestor>();
        services.AddScoped<LeadBatcher>();
        services.AddScoped<PageChangeStore>();
        services.AddScoped<CastingIngestor>();
        services.AddScoped<DataSourceRunner>();
        services.AddScoped<DataSourceSeeder>();

        // Generic teatro scraper (used by handler for sources without a dedicated scraper)
        services.AddScoped<IGenericTeatroBandoScraper, GenericTeatroBandoScraper>();

        // Bandi scrapers (P1)
        services.AddScoped<IBandoScraperStrategy, InpaBandoScraper>();
        services.AddScoped<IBandoScraperStrategy, GazzettaBandoScraper>();
        services.AddScoped<IBandoScraperStrategy, MicSpettacoloBandoScraper>();
        services.AddScoped<IBandoScraperStrategy, TeatroAllaScalaBandoScraper>();
        services.AddScoped<IBandoScraperStrategy, OperaRomaBandoScraper>();
        services.AddScoped<IBandoScraperStrategy, TcboBandoScraper>();
        services.AddScoped<IBandoScraperStrategy, SanCarloBandoScraper>();
        services.AddScoped<IBandoScraperStrategy, TeatroMassimoBandoScraper>();
        services.AddScoped<IBandoScraperStrategy, TeatroStabileTorinoBandoScraper>();

        // Scrapers (Italian)
        services.AddScoped<ICastingScraperStrategy, TiconsiglioScraper>();
        services.AddScoped<ICastingScraperStrategy, AttoriCastingScraper>();
        services.AddScoped<ICastingScraperStrategy, IMoviezScraper>();
        services.AddScoped<ICastingScraperStrategy, ICastingScraper>();
        services.AddScoped<ICastingScraperStrategy, CastingEProviniScraper>();

        // Scrapers (International)
        services.AddScoped<ICastingScraperStrategy, MandyScraper>();
        services.AddScoped<ICastingScraperStrategy, BackstageScraper>();

        // Connettori (scoperti per scansione) e sink lead di default
        services.AddConnectors();
        services.TryAddScoped<ILeadSink, Persistence.Repositories.CrmLeadSink>();

        // Use cases
        services.AddScoped<ScrapeAllSourcesHandler>();
        services.AddScoped<GetCastingCallsHandler>();
        services.AddScoped<MarkAsFavoriteHandler>();
        services.AddScoped<MarkAsAppliedHandler>();
        services.AddScoped<UnmarkAsAppliedHandler>();
        services.AddScoped<ToggleHiddenHandler>();
        services.AddScoped<UpdateUserProfileHandler>();

        return services;
    }

    /// <summary>
    /// Registra per scansione dell'assembly Infrastructure ogni classe concreta IDataSourceConnector (scoped)
    /// e applica ogni IConnectorModule (costruttore senza parametri). Un nuovo connettore non richiede
    /// modifiche a file condivisi.
    /// </summary>
    public static IServiceCollection AddConnectors(this IServiceCollection services)
    {
        var asm = typeof(DependencyInjection).Assembly;
        foreach (var type in asm.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false }))
        {
            if (typeof(IDataSourceConnector).IsAssignableFrom(type))
                services.AddScoped(typeof(IDataSourceConnector), type);
            if (typeof(IConnectorModule).IsAssignableFrom(type) && type.GetConstructor(Type.EmptyTypes) is not null)
                ((IConnectorModule)Activator.CreateInstance(type)!).Register(services);
        }
        services.AddScoped<ConnectorRegistry>();
        return services;
    }

    /// <summary>Crea le righe DataSource mancanti (connettori e scraper casting legacy). Dopo MigrateAsync.</summary>
    public static async Task SeedDataSourcesAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<DataSourceSeeder>().SeedAsync(ct);
    }

    public static async Task MigrateAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CastingRadarDbContext>();
        try
        {
            await db.Database.MigrateAsync();
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == "42P07")
        {
            // Table already exists but not tracked in __EFMigrationsHistory.
            // Mark all pending migrations as applied without re-executing them.
            var applied = await db.Database.GetAppliedMigrationsAsync();
            var pending = db.Database.GetPendingMigrations()
                .Except(applied);
            foreach (var migration in pending)
            {
                await db.Database.ExecuteSqlRawAsync(
                    $"INSERT INTO \"__EFMigrationsHistory\" (\"MigrationId\", \"ProductVersion\") VALUES ('{migration}', '9.0.0')");
            }
        }

        await SanitizeStoredTextAsync(db, scope.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger("TextBackfill"));
    }

    /// <summary>Backfill idempotente: ripulisce Description/BodyText gia' salvati (HTML/template/CSS/JS). ContentHash invariato.</summary>
    public static async Task<int> SanitizeStoredTextAsync(CastingRadarDbContext db, ILogger? logger = null, CancellationToken ct = default)
    {
        try
        {
            var calls = await db.CastingCalls
                .Where(c => c.Description.Contains("<") || c.Description.Contains("{") || c.Description.Contains("&") || c.Description.Contains("}") || c.Description.Contains(";") || c.Description.Contains("\uFFFD") || c.Description.Contains("%PDF"))
                .ToListAsync(ct);
            var bandi = await db.Bandi
                .Where(b => b.BodyText.Contains("<") || b.BodyText.Contains("{") || b.BodyText.Contains("&") || b.BodyText.Contains("}") || b.BodyText.Contains(";") || b.BodyText.Contains("\uFFFD") || b.BodyText.Contains("%PDF"))
                .ToListAsync(ct);
            var c1 = calls.Count(c => c.SanitizeText());
            var c2 = bandi.Count(b => b.SanitizeText());
            if (c1 + c2 > 0) await db.SaveChangesAsync(ct);
            logger?.LogInformation("Text backfill: {Calls} casting e {Bandi} bandi ripuliti", c1, c2);
            return c1 + c2;
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Text backfill fallito (non fatale)");
            return 0;
        }
    }
}
