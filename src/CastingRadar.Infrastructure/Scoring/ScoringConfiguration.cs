using System.Reflection;
using CastingRadar.Application.Connectors;
using CastingRadar.Application.Scoring;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CastingRadar.Infrastructure.Scoring;

/// <summary>
/// Carica i profili di scoring (design §4.2): risorsa incorporata bando-scoring.baseline.json come unica fonte di
/// verita', con profili sovrascrivibili per nome da <c>CastingRadar:BandoScoring:Profiles:&lt;nome&gt;</c> (il profilo
/// sovrascritto e' sostituito per intero). Se manca il profilo di default l'avvio fallisce (ValidateOnStart).
/// </summary>
public static class ScoringConfiguration
{
    public const string ConfigSection = "CastingRadar:BandoScoring";
    internal const string ResourceName = "CastingRadar.Infrastructure.Scoring.bando-scoring.baseline.json";

    /// <summary>Solo la risorsa incorporata, senza override.</summary>
    public static BandoScoringCatalog LoadEmbedded()
    {
        var asm = typeof(ScoringConfiguration).Assembly;
        using var stream = asm.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Risorsa '{ResourceName}' non trovata nell'assembly Infrastructure");
        using var reader = new StreamReader(stream);
        return BandoScoringCatalog.FromJson(reader.ReadToEnd());
    }

    /// <summary>Risorsa incorporata + override da configurazione.</summary>
    public static BandoScoringCatalog Load(IConfiguration configuration)
    {
        var catalog = LoadEmbedded();
        var overrides = configuration.GetSection(ConfigSection).Get<BandoScoringCatalog>();
        if (overrides is not null)
            foreach (var (name, profile) in overrides.Profiles)
                catalog.Profiles[name] = profile;
        return catalog.Validate();
    }
}

/// <summary>Registra catalogo, scorer ed evaluator (scoperto da AddConnectors, nessuna modifica a DependencyInjection.cs).</summary>
public sealed class ScoringModule : IConnectorModule
{
    public void Register(IServiceCollection services)
    {
        services.AddOptions<BandoScoringCatalog>()
            .Configure<IServiceProvider>((options, sp) =>
            {
                // Senza IConfiguration (host minimale, test) vale solo la risorsa incorporata.
                var configuration = sp.GetService<IConfiguration>();
                options.Profiles = (configuration is null ? ScoringConfiguration.LoadEmbedded().Validate() : ScoringConfiguration.Load(configuration)).Profiles;
            })
            .Validate(c => c.Profiles.ContainsKey(BandoScoringCatalog.DefaultProfileName),
                $"Scoring bandi: profilo '{BandoScoringCatalog.DefaultProfileName}' mancante")
            .ValidateOnStart();
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<BandoScoringCatalog>>().Value.Validate());
        services.AddScoped<IBandoScorer, BandoScorer>();
        services.AddScoped<IBandoEvaluator, BandoEvaluator>();
    }
}
