namespace CastingRadar.Application.Scoring;

/// <summary>Scorer configurabile (design §4.2): tutti i pesi e le soglie vengono dal <see cref="BandoScoringProfile"/>. Il clock e' iniettato.</summary>
public sealed class BandoScorer(BandoScoringCatalog catalog, TimeProvider clock) : IBandoScorer
{
    public BandoScoringResult Score(BandoScoringInput input)
    {
        var profile = catalog.Get(input.ProfileName);
        var text = BandoClassifier.CleanText($"{input.Title} {input.BodyText}");
        var normalized = text.ToLowerInvariant();

        var isArtistic = IsArtistic(profile, normalized);
        var discipline = input.Discipline ?? BandoClassifier.InferDiscipline(input.Title, input.BodyText);
        var role = input.Role ?? BandoClassifier.InferRole(profile, input.Title, input.BodyText);
        var confidence = Confidence(profile, normalized, input.IsOfficial, role, discipline, input.Deadline);
        var status = Status(profile, input.Deadline, confidence, role, discipline);
        return new BandoScoringResult(isArtistic, role, discipline, confidence, status);
    }

    public bool LooksCuratedAndArtistic(string title, string? profileName = null)
    {
        var profile = catalog.Get(profileName);
        var text = title.ToLowerInvariant();
        return (profile.CuratedTitleKeywords.Any(k => text.Contains(k))
                || profile.EnglishCuratedKeywords.Any(k => text.Contains(k)))
            && PositiveScore(profile, text) > 0m
            && !profile.HardExcluded.Any(k => text.Contains(k));
    }

    public string? DefaultDestinatario(string? profileName) => catalog.Get(profileName).DefaultDestinatario;

    private static bool IsArtistic(BandoScoringProfile p, string normalized)
    {
        if (p.HardExcluded.Any(k => normalized.Contains(k))) return false;
        return PositiveScore(p, normalized) - PenaltyScore(p, normalized) >= p.ArtisticMinScore;
    }

    private static decimal Confidence(
        BandoScoringProfile p, string normalized, bool isOfficial, string? role, string? discipline, DateTime? deadline)
    {
        var score = isOfficial ? p.BaseOfficial : p.BaseNonOfficial;
        score += PositiveScore(p, normalized);
        score -= PenaltyScore(p, normalized);
        if (p.ConcorsoKeywords.Any(k => normalized.Contains(k))) score += p.ConcorsoBonus;
        if (role is not null) score += p.RoleBonus;
        if (discipline is not null && !string.Equals(discipline, BandoClassifier.FallbackDiscipline, StringComparison.OrdinalIgnoreCase))
            score += p.DisciplineBonus;
        if (deadline.HasValue) score += p.DeadlineBonus;
        if (p.HardExcluded.Any(k => normalized.Contains(k))) score -= p.HardExcludedPenalty;
        return Math.Clamp(score, p.ClampMin, p.ClampMax);
    }

    private string Status(BandoScoringProfile p, DateTime? deadline, decimal confidence, string? role, string? discipline)
    {
        if (deadline.HasValue && deadline.Value.Date < clock.GetUtcNow().UtcDateTime.Date) return "Scaduto";
        if (confidence < p.PublishedMinConfidence || role is null
            || string.Equals(discipline, BandoClassifier.FallbackDiscipline, StringComparison.OrdinalIgnoreCase))
            return "Da rivedere";
        return "Pubblicato";
    }

    private static decimal PositiveScore(BandoScoringProfile p, string text) =>
        p.HighSignal.Concat(p.MediumSignal).Where(k => text.Contains(k.Keyword)).Sum(k => k.Weight);

    private static decimal PenaltyScore(BandoScoringProfile p, string text) =>
        p.ReviewPenalty.Where(k => text.Contains(k.Keyword)).Sum(k => k.Weight);
}
