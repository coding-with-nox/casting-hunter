using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Entities;

/// <summary>Tag di ricerca che filtra gli annunci (casting o bandi). Term salvato trim + minuscolo.</summary>
public class SearchTag
{
    public const int MaxTermLength = 60;

    public int Id { get; private set; }
    public TagScope Scope { get; private set; }
    public TagMode Mode { get; private set; }
    public string Term { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }
    public string? OwnerId { get; private set; }

    private SearchTag() { }

    /// <summary>Normalizza e valida il termine: non vuoto, max 60, '*' ammesso solo come ultimo carattere e non da solo.</summary>
    public static bool TryNormalizeTerm(string? raw, out string term, out string? error)
    {
        term = raw?.Trim().ToLowerInvariant() ?? string.Empty;
        error = null;
        if (term.Length == 0) error = "Termine obbligatorio";
        else if (term.Length > MaxTermLength) error = $"Termine troppo lungo (max {MaxTermLength})";
        else if (term.IndexOf('*') is var i && i >= 0 && i != term.Length - 1)
            error = "'*' ammesso solo alla fine del termine";
        else if (term == "*") error = "Il termine non può essere solo '*'";
        return error is null;
    }

    public static SearchTag Create(TagScope scope, TagMode mode, string term, string? ownerId = null)
    {
        if (!TryNormalizeTerm(term, out var normalized, out var error))
            throw new ArgumentException(error, nameof(term));
        return new SearchTag
        {
            Scope = scope, Mode = mode, Term = normalized, CreatedAt = DateTime.UtcNow, OwnerId = ownerId
        };
    }
}
