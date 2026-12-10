namespace CastingRadar.Application.Connectors;

public enum ConnectorFailureKind { Http, Timeout, Tls, Blocked, Parse, Config }

/// <summary>
/// Errore atteso di un connettore. Il runner lo traduce in <c>LastRunError</c> mantenendo i testi legacy
/// ("HTTP 404", "Timeout", "Endpoint non raggiungibile"). Se lanciata dopo aver gia' emesso item il run e' Partial.
/// </summary>
public sealed class ConnectorException(ConnectorFailureKind kind, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public ConnectorFailureKind Kind { get; } = kind;
}
