namespace CastingRadar.Application.Scoring;

/// <summary>
/// Input dello scoring. <see cref="Role"/> e <see cref="Discipline"/>, se forniti dal connettore, hanno precedenza
/// sull'inferenza. <see cref="ProfileName"/> null = profilo di default.
/// </summary>
public sealed record BandoScoringInput(
    string Title, string BodyText, bool IsOfficial, DateTime? Deadline, string? ProfileName,
    string? Role = null, string? Discipline = null);

public sealed record BandoScoringResult(bool IsArtistic, string? Role, string? Discipline, decimal Confidence, string Status);

public interface IBandoScorer
{
    BandoScoringResult Score(BandoScoringInput input);

    /// <summary>Titolo di link di una fonte curata (P3) che sembra un bando artistico (parole del profilo).</summary>
    bool LooksCuratedAndArtistic(string title, string? profileName = null);

    /// <summary>Destinatario di default del profilo (nome enum) o null.</summary>
    string? DefaultDestinatario(string? profileName);
}
