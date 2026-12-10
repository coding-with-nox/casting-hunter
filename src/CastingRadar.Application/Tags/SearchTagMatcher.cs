using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Tags;

public sealed record TagTerm(TagMode Mode, string Term);

/// <param name="Included">true se l'annuncio passa il filtro tag.</param>
/// <param name="ExcludedReason">motivo breve in italiano se escluso, altrimenti null.</param>
/// <param name="MatchedTags">termini Include/Require trovati nel testo.</param>
public sealed record TagMatchResult(bool Included, string? ExcludedReason, IReadOnlyList<string> MatchedTags);

/// <summary>
/// Matching unico dei tag di ricerca. Testo = titolo + descrizione; confronto case/accent-insensitive,
/// a parola intera; un '*' finale indica prefisso (attri* -> attrice, attrici).
/// Regole: escluso se contiene un Exclude; escluso se manca un Require; se esistono Include serve almeno uno.
/// </summary>
public sealed class SearchTagMatcher
{
    private sealed record Rule(TagMode Mode, string Term, Regex Pattern);

    private readonly List<Rule> _rules;

    public SearchTagMatcher(IEnumerable<TagTerm> tags)
    {
        _rules = tags
            .Select(t => (t, norm: Normalize(t.Term)))
            .Where(x => x.norm.Length > 0 && x.norm != "*")
            .Select(x => new Rule(x.t.Mode, x.t.Term, BuildPattern(x.norm)))
            .ToList();
    }

    public bool HasRules => _rules.Count > 0;

    public TagMatchResult Evaluate(string? title, string? description)
    {
        if (_rules.Count == 0) return new TagMatchResult(true, null, []);

        var text = Normalize($"{title} {description}");
        bool Hit(Rule r) => r.Pattern.IsMatch(text);

        var contained = _rules.Where(r => r.Mode == TagMode.Exclude && Hit(r)).Select(r => r.Term).ToList();
        var matched = _rules.Where(r => r.Mode != TagMode.Exclude && Hit(r)).Select(r => r.Term).Distinct().ToList();

        if (contained.Count > 0)
            return new TagMatchResult(false, "contiene: " + string.Join(", ", contained.Distinct()), matched);

        var missing = _rules.Where(r => r.Mode == TagMode.Require && !Hit(r)).Select(r => r.Term).Distinct().ToList();
        if (missing.Count > 0)
            return new TagMatchResult(false, "manca: " + string.Join(", ", missing), matched);

        var hasInclude = _rules.Any(r => r.Mode == TagMode.Include);
        if (hasInclude && !_rules.Any(r => r.Mode == TagMode.Include && Hit(r)))
            return new TagMatchResult(false, "nessun tag da includere", matched);

        return new TagMatchResult(true, null, matched);
    }

    private static Regex BuildPattern(string normalized)
    {
        var prefix = normalized.EndsWith('*');
        var term = Regex.Replace(prefix ? normalized[..^1] : normalized, @"\s+", " ");
        // Frasi multi-parola: qualunque sequenza di spazi/a-capo nel testo separa le parole.
        var body = Regex.Escape(term).Replace(@"\ ", @"\s+");
        var pattern = @"(?<![\p{L}\p{N}])" + body + (prefix ? "" : @"(?![\p{L}\p{N}])");
        return new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    }

    /// <summary>Minuscolo, Unicode FormD senza diacritici.</summary>
    public static string Normalize(string? s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        var d = s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (var c in d)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
