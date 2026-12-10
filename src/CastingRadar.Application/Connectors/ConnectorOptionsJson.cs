using System.Text.Json;
using System.Text.Json.Serialization;

namespace CastingRadar.Application.Connectors;

/// <summary>
/// Deserializzazione di DataSource.OptionsJson: camelCase, enum come stringa, membri sconosciuti rifiutati
/// (un refuso nelle opzioni e' un errore di configurazione, non un valore ignorato in silenzio).
/// </summary>
public static class ConnectorOptionsJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>null/vuoto = opzioni di default (<c>new T()</c>). Errore = ConnectorException(Config).</summary>
    public static T Parse<T>(string? json) where T : new()
    {
        if (string.IsNullOrWhiteSpace(json)) return new T();
        try
        {
            return JsonSerializer.Deserialize<T>(json, Options) ?? new T();
        }
        catch (JsonException ex)
        {
            throw new ConnectorException(ConnectorFailureKind.Config, $"Opzioni non valide: {ex.Message}", ex);
        }
    }
}
