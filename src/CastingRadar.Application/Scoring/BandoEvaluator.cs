using System.Text.Json;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Entities;

namespace CastingRadar.Application.Scoring;

/// <summary>
/// Valutazione dei candidati con lo scorer configurabile. Profilo scelto da OptionsJson.scoringProfile della fonte
/// (default: baseline). Campi forniti dal connettore (Discipline, Role, IssuerType, IssuerName) hanno precedenza.
/// </summary>
public sealed class BandoEvaluator(IBandoScorer scorer) : IBandoEvaluator
{
    public BandoEvaluation Evaluate(DataSource source, BandoCandidate c)
    {
        var profile = ReadScoringProfile(source.OptionsJson);
        var r = scorer.Score(new BandoScoringInput(c.Title, c.BodyText, source.IsOfficial, c.Deadline, profile, c.Role, c.Discipline));
        return new BandoEvaluation(
            r.IsArtistic,
            BandoClassifier.CleanText(c.Title),
            BandoClassifier.CleanText(c.BodyText),
            c.IssuerName ?? BandoClassifier.InferIssuerName(source.Name, c.Title, c.BodyText),
            c.IssuerType ?? BandoClassifier.InferIssuerType(source),
            r.Discipline, r.Role, r.Confidence, r.Status,
            (source.Category ?? string.Empty).Contains("P1", StringComparison.OrdinalIgnoreCase),
            scorer.DefaultDestinatario(profile));
    }

    /// <summary>Legge solo "scoringProfile" (le opzioni complete le valida il connettore).</summary>
    internal static string? ReadScoringProfile(string? optionsJson)
    {
        if (string.IsNullOrWhiteSpace(optionsJson)) return null;
        try
        {
            using var doc = JsonDocument.Parse(optionsJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("scoringProfile", out var p)
                && p.ValueKind == JsonValueKind.String)
                return p.GetString();
        }
        catch (JsonException) { }
        return null;
    }
}
