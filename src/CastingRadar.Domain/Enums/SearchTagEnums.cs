using System.Text.Json.Serialization;

namespace CastingRadar.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TagScope
{
    Casting,
    Bandi
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TagMode
{
    Include,
    Require,
    Exclude
}
