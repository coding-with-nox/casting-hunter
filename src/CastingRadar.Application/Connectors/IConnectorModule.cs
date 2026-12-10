using Microsoft.Extensions.DependencyInjection;

namespace CastingRadar.Application.Connectors;

/// <summary>
/// Per i rari connettori che richiedono servizi aggiuntivi. Ogni classe concreta che lo implementa nell'assembly
/// Infrastructure e' scoperta da AddConnectors() (istanziata con costruttore senza parametri).
/// </summary>
public interface IConnectorModule
{
    void Register(IServiceCollection services);
}
