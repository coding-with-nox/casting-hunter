using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Infrastructure.Connectors.Common;

/// <summary>
/// Base opzionale per le opzioni (DataSource.OptionsJson) dei connettori: campi comuni del design.
/// I membri sconosciuti nel JSON sono rifiutati (ConnectorException Config).
/// </summary>
public class ConnectorOptions
{
    /// <summary>Destinatario assegnato ai bandi che il connettore non classifica (es. Compagnia per UE).</summary>
    public Destinatario? DefaultDestinatario { get; set; }
    public bool EmitLeads { get; set; }
    public string? ScoringProfile { get; set; }
    public int? MaxPages { get; set; }
    /// <summary>false (default): lead con CF di persona fisica (16 caratteri) scartati.</summary>
    public bool AllowNaturalPersons { get; set; }

    /// <summary>Parse stretto. null/vuoto = default. Errore = ConnectorException(Config).</summary>
    public static T Parse<T>(string? json) where T : new() => ConnectorOptionsJson.Parse<T>(json);

    /// <summary>Per ValidateOptions: parse + controllo di un intervallo.</summary>
    public static void RequireRange(string name, int? value, int min, int max)
    {
        if (value is { } v && (v < min || v > max))
            throw new ConnectorException(ConnectorFailureKind.Config, $"Opzione '{name}' fuori intervallo ({min}-{max})");
    }

    public static void Require(bool condition, string message)
    {
        if (!condition) throw new ConnectorException(ConnectorFailureKind.Config, message);
    }
}
