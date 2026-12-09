using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.PageMonitor;

/// <summary>Opzioni di una fonte PageMonitor (DataSource.OptionsJson, camelCase). Membri sconosciuti rifiutati.</summary>
public sealed class PageMonitorOptions
{
    public const int DefaultMinTextLength = 200;

    /// <summary>Selettore CSS che limita la regione hashata (default: tutto il body).</summary>
    public string? Selector { get; set; }

    /// <summary>Selettori CSS rimossi prima dell'hash (contatori, date, banner, token...).</summary>
    public List<string>? IgnoreSelectors { get; set; }

    /// <summary>Sotto questa lunghezza di testo la pagina e' considerata un guscio vuoto (JavaScript).</summary>
    public int? MinTextLength { get; set; }

    public int EffectiveMinTextLength => MinTextLength ?? DefaultMinTextLength;

    /// <summary>Impronta delle opzioni che cambiano l'hash: se cambiano, il rilievo successivo e' una nuova baseline.</summary>
    public string Fingerprint() =>
        string.Join('\n', new[] { Selector ?? string.Empty }.Concat((IgnoreSelectors ?? []).Select(s => s.Trim())));

    public void Validate()
    {
        ConnectorOptions.RequireRange(nameof(MinTextLength), MinTextLength, 0, 100_000);
        if (Selector is not null) PageHashNormalizer.ValidateSelector(nameof(Selector), Selector);
        foreach (var s in IgnoreSelectors ?? []) PageHashNormalizer.ValidateSelector(nameof(IgnoreSelectors), s);
    }
}
