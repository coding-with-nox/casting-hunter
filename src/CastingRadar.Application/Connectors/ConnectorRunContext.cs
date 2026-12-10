using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Connectors;

/// <summary>Policy di rispetto della fonte in esecuzione.</summary>
public sealed record ConnectorRunPolicy(string SourceName, RobotsPolicy RobotsPolicy, UserAgentPolicy UserAgentPolicy, int? MinDelayMs);

/// <summary>
/// Contesto ambiente (AsyncLocal) impostato dal runner durante FetchAsync. Gli scraper legacy usano il client
/// nominato "Scraper": il PoliteHttpHandler legge questa policy e applica robots, rate limit e User-Agent
/// senza modificare il loro codice. Senza contesto il handler e' pass-through.
/// </summary>
public static class ConnectorRunContext
{
    private static readonly AsyncLocal<ConnectorRunPolicy?> Holder = new();

    public static ConnectorRunPolicy? Current => Holder.Value;

    public static IDisposable Use(ConnectorRunPolicy policy)
    {
        var previous = Holder.Value;
        Holder.Value = policy;
        return new Restore(previous);
    }

    private sealed class Restore(ConnectorRunPolicy? previous) : IDisposable
    {
        public void Dispose() => Holder.Value = previous;
    }
}
