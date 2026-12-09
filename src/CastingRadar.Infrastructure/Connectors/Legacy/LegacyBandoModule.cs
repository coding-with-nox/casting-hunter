using CastingRadar.Application.Connectors;
using CastingRadar.Application.UseCases.ScrapeBandiPhaseOne;
using Microsoft.Extensions.DependencyInjection;

namespace CastingRadar.Infrastructure.Connectors.Legacy;

/// <summary>Registrazione dei servizi del flusso bandi legacy (scoperta da AddConnectors, nessuna modifica a DependencyInjection.cs).</summary>
public sealed class LegacyBandoModule : IConnectorModule
{
    public void Register(IServiceCollection services)
    {
        services.AddScoped<CuratedLinksBandoScraper>();
        services.AddScoped<ScrapeBandiPhaseOneHandler>();
    }
}
