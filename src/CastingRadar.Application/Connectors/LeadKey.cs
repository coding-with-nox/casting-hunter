using System.Globalization;
using System.Text;

namespace CastingRadar.Application.Connectors;

/// <summary>
/// Normalizzazione condivisa tra connettori, runner e CRM (CrmLeadSink) per la dedup delle organizzazioni:
/// 1) codice fiscale normalizzato; 2) nome + comune normalizzati.
/// </summary>
public static class LeadKey
{
    /// <summary>Casefold, senza diacritici ne' punteggiatura, spazi collassati. null/vuoto -> "".</summary>
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        var lastSpace = true;
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(char.ToLowerInvariant(ch));
                lastSpace = false;
            }
            else if (!lastSpace)
            {
                sb.Append(' ');
                lastSpace = true;
            }
        }
        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Trim + maiuscolo; valido solo il formato (11 cifre, oppure 16 alfanumerici). Nessun checksum.
    /// Formato errato -> null (si usa il fallback nome+comune).
    /// </summary>
    public static string? NormalizeCodiceFiscale(string? cf)
    {
        if (string.IsNullOrWhiteSpace(cf)) return null;
        var v = cf.Trim().ToUpperInvariant();
        if (v.Length == 11 && v.All(char.IsAsciiDigit)) return v;
        if (v.Length == 16 && v.All(char.IsAsciiLetterOrDigit)) return v;
        return null;
    }

    /// <summary>Un CF di 16 caratteri appartiene a una persona fisica (da scartare salvo allowNaturalPersons).</summary>
    public static bool IsNaturalPerson(string? cf) => NormalizeCodiceFiscale(cf) is { Length: 16 };

    /// <summary>Chiave nome+comune normalizzati ("denominazione|comune").</summary>
    public static string NameKey(string? denominazione, string? comune) =>
        $"{Normalize(denominazione)}|{Normalize(comune)}";

    /// <summary>Chiave di dedup: "cf:&lt;CF&gt;" se valido, altrimenti "name:&lt;nome|comune&gt;".</summary>
    public static string For(string? denominazione, string? comune, string? codiceFiscale) =>
        NormalizeCodiceFiscale(codiceFiscale) is { } cf ? $"cf:{cf}" : $"name:{NameKey(denominazione, comune)}";

    public static string For(LeadCandidate c) => For(c.Denominazione, c.Comune, c.CodiceFiscale);
}
