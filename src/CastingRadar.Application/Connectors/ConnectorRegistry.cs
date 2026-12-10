namespace CastingRadar.Application.Connectors;

/// <summary>Risolve il connettore dal ConnectorType della fonte (case-insensitive).</summary>
public sealed class ConnectorRegistry
{
    private readonly Dictionary<string, IDataSourceConnector> _byType;

    public ConnectorRegistry(IEnumerable<IDataSourceConnector> connectors)
    {
        _byType = new(StringComparer.OrdinalIgnoreCase);
        foreach (var c in connectors)
        {
            if (!_byType.TryAdd(c.ConnectorType, c))
                throw new InvalidOperationException($"ConnectorType duplicato: '{c.ConnectorType}'");
        }
    }

    public IReadOnlyCollection<IDataSourceConnector> All => _byType.Values;

    public bool TryGet(string connectorType, out IDataSourceConnector connector) =>
        _byType.TryGetValue(connectorType, out connector!);

    /// <summary>Lancia ConnectorException(Config) se il tipo non e' registrato.</summary>
    public IDataSourceConnector Get(string connectorType) =>
        TryGet(connectorType, out var c)
            ? c
            : throw new ConnectorException(ConnectorFailureKind.Config, $"Connettore '{connectorType}' non registrato");
}
