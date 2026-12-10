using CastingRadar.Domain.Entities;

namespace CastingRadar.Application.Connectors;

/// <summary>Crea il fetcher con le policy (robots, User-Agent, ritardo) della fonte.</summary>
public interface IPoliteFetcherFactory
{
    IPoliteFetcher Create(DataSource source);
}
