using System.Text.Json.Serialization;

namespace CastingRadar.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SourceRegion
{
    Italy,
    Europe,
    International
}
