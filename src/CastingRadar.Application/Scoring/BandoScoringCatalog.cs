using System.Text.Json;

namespace CastingRadar.Application.Scoring;

/// <summary>Insieme dei profili di scoring per nome (case-insensitive).</summary>
public sealed class BandoScoringCatalog
{
    /// <summary>Profilo usato quando la fonte non ne indica uno (OptionsJson.scoringProfile).</summary>
    public const string DefaultProfileName = "baseline";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public Dictionary<string, BandoScoringProfile> Profiles { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Legge <c>{ "profiles": { "nome": {...} } }</c>.</summary>
    public static BandoScoringCatalog FromJson(string json)
    {
        var parsed = JsonSerializer.Deserialize<BandoScoringCatalog>(json, JsonOptions)
            ?? throw new InvalidOperationException("Configurazione scoring bandi vuota");
        parsed.Profiles = new Dictionary<string, BandoScoringProfile>(parsed.Profiles, StringComparer.OrdinalIgnoreCase);
        return parsed;
    }

    /// <summary>Fallisce con messaggio chiaro se manca il profilo di default o un profilo e' incompleto.</summary>
    public BandoScoringCatalog Validate()
    {
        if (!Profiles.ContainsKey(DefaultProfileName))
            throw new InvalidOperationException(
                $"Scoring bandi: profilo '{DefaultProfileName}' mancante (CastingRadar:BandoScoring / bando-scoring.baseline.json)");
        foreach (var (name, p) in Profiles)
        {
            if (p.HighSignal is null || p.MediumSignal is null || p.ReviewPenalty is null || p.HardExcluded is null
                || p.ConcorsoKeywords is null || p.CuratedTitleKeywords is null || p.EnglishCuratedKeywords is null)
                throw new InvalidOperationException($"Scoring bandi: profilo '{name}' incompleto (liste mancanti)");
        }
        return this;
    }

    public BandoScoringProfile Get(string? name)
    {
        var key = string.IsNullOrWhiteSpace(name) ? DefaultProfileName : name.Trim();
        return Profiles.TryGetValue(key, out var p)
            ? p
            : throw new InvalidOperationException($"Scoring bandi: profilo '{key}' non definito");
    }
}
