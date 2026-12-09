using System.Text.RegularExpressions;
using CastingRadar.Application.Connectors;
using CastingRadar.Application.UseCases.ScrapeBandiPhaseOne;
using CastingRadar.Domain.Entities;

namespace CastingRadar.Application.Scoring;

/// <summary>
/// Adattatore transitorio (WP0): richiama la logica di scoring attuale di ScrapeBandiPhaseOneHandler senza
/// cambiarla. WP-S lo sostituisce con IBandoScorer/profili configurabili (golden WP-T0 invariato).
/// Campi forniti dal connettore (Discipline, Role, IssuerType, IssuerName) hanno precedenza sull'inferenza.
/// </summary>
public sealed class LegacyBandoEvaluator : IBandoEvaluator
{
    public BandoEvaluation Evaluate(DataSource source, BandoCandidate c)
    {
        var text = ScrapeBandiPhaseOneHandler.CleanText($"{c.Title} {c.BodyText}");
        var isArtistic = ScrapeBandiPhaseOneHandler.IsArtistic(text);
        var issuerName = c.IssuerName ?? ScrapeBandiPhaseOneHandler.InferIssuerName(source.Name, c.Title, c.BodyText);
        var discipline = c.Discipline ?? ScrapeBandiPhaseOneHandler.InferDiscipline(c.Title, c.BodyText);
        var role = c.Role ?? ScrapeBandiPhaseOneHandler.InferRole(c.Title, c.BodyText);
        var confidence = ScrapeBandiPhaseOneHandler.CalculateConfidence(text, source, role, discipline, c.Deadline);
        var status = ScrapeBandiPhaseOneHandler.InferStatus(c.Deadline, confidence, role, discipline);
        return new BandoEvaluation(
            isArtistic,
            ScrapeBandiPhaseOneHandler.CleanText(c.Title),
            ScrapeBandiPhaseOneHandler.CleanText(c.BodyText),
            issuerName,
            c.IssuerType ?? ScrapeBandiPhaseOneHandler.InferIssuerType(source),
            discipline, role, confidence, status,
            (source.Category ?? string.Empty).Contains("P1", StringComparison.OrdinalIgnoreCase));
    }
}
