using System.Text.RegularExpressions;
using CastingRadar.Domain.Entities;

namespace CastingRadar.Application.Scoring;

/// <summary>Euristiche pure di classificazione (non sono pesi: restano nel codice). Logica invariata rispetto al handler storico.</summary>
public static class BandoClassifier
{
    /// <summary>Disciplina di ripiego: non da' bonus e porta il bando a "Da rivedere".</summary>
    public const string FallbackDiscipline = "Spettacolo";

    public static string CleanText(string value) => Regex.Replace(value, @"\s+", " ").Trim();

    public static string? InferDiscipline(string title, string bodyText)
    {
        var text = $"{title} {bodyText}".ToLowerInvariant();
        if (text.Contains("danza") || text.Contains("ballo")) return "Danza";
        if (text.Contains("orchestra") || text.Contains("music") || text.Contains("coro")) return "Musica";
        if (text.Contains("attore") || text.Contains("attrice") || text.Contains("teatro")) return "Teatro";
        return FallbackDiscipline;
    }

    /// <summary>Prima parola chiave (alta poi media, nell'ordine del profilo) presente nel testo.</summary>
    public static string? InferRole(BandoScoringProfile profile, string title, string bodyText)
    {
        var text = $"{title} {bodyText}".ToLowerInvariant();
        var role = profile.HighSignal.Concat(profile.MediumSignal)
            .Select(k => k.Keyword)
            .FirstOrDefault(keyword => text.Contains(keyword));
        return role is null ? null : CleanText(role);
    }

    public static string InferIssuerType(DataSource source)
    {
        if (source.Name.Contains("MiC", StringComparison.OrdinalIgnoreCase) ||
            source.Name.Contains("inPA", StringComparison.OrdinalIgnoreCase) ||
            source.Name.Contains("Gazzetta", StringComparison.OrdinalIgnoreCase))
        {
            return "PA";
        }

        if (source.Name.Contains("fondazioni", StringComparison.OrdinalIgnoreCase))
        {
            return "Fondazione lirico-sinfonica";
        }

        return "Teatro o organismo culturale";
    }

    public static string InferIssuerName(string sourceName, string title, string bodyText)
    {
        if (sourceName.Contains("Gazzetta", StringComparison.OrdinalIgnoreCase))
        {
            var match = Regex.Match($"{title} {bodyText}", @"(?:presso|per il|per la|presso la)\s+([A-Z][^.:\n]{4,80})", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return CleanText(match.Groups[1].Value);
            }
        }

        return sourceName;
    }
}
