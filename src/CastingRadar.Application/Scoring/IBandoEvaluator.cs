using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Entities;

namespace CastingRadar.Application.Scoring;

/// <summary>Valutazione di un candidato bando: scoring, classificazione e testo normalizzato.</summary>
public interface IBandoEvaluator
{
    BandoEvaluation Evaluate(DataSource source, BandoCandidate candidate);
}

public sealed record BandoEvaluation(
    bool IsArtistic, string Title, string BodyText, string IssuerName, string IssuerType,
    string? Discipline, string? Role, decimal Confidence, string Status, bool IsPublic,
    string? DefaultDestinatario = null);
