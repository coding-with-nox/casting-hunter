using System.Text.Json.Serialization;

namespace CastingRadar.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CastingType
{
    Film,
    TV,
    Teatro,
    Pubblicità,
    Cortometraggio,
    Internazionale,
    Altro
}
