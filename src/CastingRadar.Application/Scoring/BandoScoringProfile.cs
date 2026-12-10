namespace CastingRadar.Application.Scoring;

/// <summary>Parola chiave con il suo peso. L'ordine delle liste e' significativo (vedi <see cref="BandoClassifier.InferRole"/>).</summary>
public sealed class WeightedKeyword
{
    public required string Keyword { get; init; }
    public required decimal Weight { get; init; }
}

/// <summary>
/// Parametri dello scoring di un bando (design §4.2). Nessun valore ha un default nel codice: arrivano dalla
/// configurazione (risorsa bando-scoring.baseline.json, sovrascrivibile da CastingRadar:BandoScoring).
/// Le parole chiave sono in minuscolo: il testo e' reso minuscolo prima del confronto ordinale.
/// </summary>
public sealed class BandoScoringProfile
{
    public required IReadOnlyList<WeightedKeyword> HighSignal { get; init; }
    public required IReadOnlyList<WeightedKeyword> MediumSignal { get; init; }
    public required IReadOnlyList<WeightedKeyword> ReviewPenalty { get; init; }
    public required IReadOnlyList<string> HardExcluded { get; init; }
    /// <summary>Parole che danno <see cref="ConcorsoBonus"/> (es. "concorso", "selezione").</summary>
    public required IReadOnlyList<string> ConcorsoKeywords { get; init; }
    /// <summary>Parole italiane richieste nel titolo dei link delle fonti curate (P3).</summary>
    public required IReadOnlyList<string> CuratedTitleKeywords { get; init; }
    public required IReadOnlyList<string> EnglishCuratedKeywords { get; init; }

    public required decimal ArtisticMinScore { get; init; }
    public required decimal BaseOfficial { get; init; }
    public required decimal BaseNonOfficial { get; init; }
    public required decimal ConcorsoBonus { get; init; }
    public required decimal RoleBonus { get; init; }
    public required decimal DisciplineBonus { get; init; }
    public required decimal DeadlineBonus { get; init; }
    public required decimal HardExcludedPenalty { get; init; }
    public required decimal ClampMin { get; init; }
    public required decimal ClampMax { get; init; }
    public required decimal PublishedMinConfidence { get; init; }

    /// <summary>Destinatario assegnato ai bandi della fonte se il connettore non lo indica (nome dell'enum Destinatario).</summary>
    public string? DefaultDestinatario { get; init; }
}
