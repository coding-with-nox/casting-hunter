using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Connectors;

[Flags]
public enum ConnectorOutputs
{
    None = 0,
    Bando = 1,
    Lead = 2,
    PageChange = 4,
    Casting = 8,
}

/// <summary>
/// Connettore = produttore puro. Normalizzazione, scoring, dedup, persistenza, provenienza e invio lead
/// sono della pipeline comune (DataSourceRunner). Non usare HttpClient/IHttpClientFactory/DbContext/repository:
/// la rete passa da <see cref="ConnectorContext.Http"/>. Errori attesi = <see cref="ConnectorException"/>.
/// Registrazione automatica per scansione dell'assembly Infrastructure (AddConnectors).
/// </summary>
public interface IDataSourceConnector
{
    /// <summary>Stabile e immutabile: coincide con DataSource.ConnectorType.</summary>
    string ConnectorType { get; }
    DataSourceKind Kind { get; }
    ConnectorOutputs Outputs { get; }
    /// <summary>Righe create dal seeder se mancano (Kind, Name). Mai sovrascrive modifiche utente.</summary>
    IReadOnlyList<DataSourceSeed> Seeds { get; }
    /// <summary>Lancia ConnectorException(Config) se le opzioni non sono valide.</summary>
    void ValidateOptions(string? optionsJson);
    IAsyncEnumerable<ConnectorItem> FetchAsync(ConnectorContext ctx, CancellationToken ct);
}
