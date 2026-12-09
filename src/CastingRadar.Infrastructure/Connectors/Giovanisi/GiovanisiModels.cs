using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.Giovanisi;

/// <summary>Opzioni di DataSource.OptionsJson per giovanisi-wp.</summary>
public sealed class GiovanisiOptions : ConnectorOptions
{
    /// <summary>Elementi per pagina (1-100, limite dell'API WordPress). Default 100.</summary>
    public int PerPage { get; set; } = 100;

    /// <summary>Endpoint della collezione WordPress. Default: https://giovanisi.it/wp-json/wp/v2/bando</summary>
    public string? EndpointUrl { get; set; }
}
