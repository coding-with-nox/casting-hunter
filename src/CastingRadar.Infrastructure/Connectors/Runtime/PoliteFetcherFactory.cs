using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Infrastructure.Connectors.Runtime;

public sealed class PoliteFetcherFactory(
    IHttpClientFactory httpFactory, RobotsService robots, HostThrottle throttle, ScrapingOptions options,
    TimeProvider clock, ILoggerFactory loggers) : IPoliteFetcherFactory
{
    public IPoliteFetcher Create(DataSource source) =>
        new PoliteFetcher(httpFactory, robots, throttle, options, clock,
            loggers.CreateLogger($"PoliteFetcher.{source.Name}"),
            new ConnectorRunPolicy(source.Name, source.RobotsPolicy, source.UserAgentPolicy, source.MinDelayMs));
}
