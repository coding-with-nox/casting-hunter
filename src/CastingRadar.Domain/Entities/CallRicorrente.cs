using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Entities;

/// <summary>
/// Registro delle call che si ripetono (design §6.10). Le aperture sono stime da verificare:
/// serve a sapere quando andare a controllare, non a dichiarare bandi aperti.
/// </summary>
public class CallRicorrente
{
    public int Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Category { get; private set; } = string.Empty;
    /// <summary>Testo originale (es. "feb→mar", "estate→ott").</summary>
    public string ApertureText { get; private set; } = string.Empty;
    /// <summary>Valorizzati solo se il testo e' inequivocabile (mesi nominati, 1-12).</summary>
    public int? ApertureFromMonth { get; private set; }
    public int? ApertureToMonth { get; private set; }
    public Ricorrenza Recurrence { get; private set; } = Ricorrenza.NonDefinita;
    public bool IsEstimate { get; private set; }
    public string? Url { get; private set; }
    public ProgettoTarget TargetProject { get; private set; } = ProgettoTarget.NonSpecificato;
    /// <summary>Testo originale della colonna "Adatta a".</summary>
    public string? TargetNote { get; private set; }
    /// <summary>Fonte PageMonitor collegata, se la call ha un URL.</summary>
    public int? DataSourceId { get; private set; }
    public DateTime? LastCheckedAt { get; private set; }
    public DateTime? LastChangeDetectedAt { get; private set; }
    public DateTime? VerifiedAt { get; private set; }
    public Reliability Reliability { get; private set; } = Reliability.DaVerificare;
    public string? Notes { get; private set; }
    public string? Origin { get; private set; }

    private CallRicorrente() { }

    public static CallRicorrente Create(
        string name, string category, string apertureText,
        Ricorrenza recurrence = Ricorrenza.NonDefinita, bool isEstimate = false,
        int? apertureFromMonth = null, int? apertureToMonth = null, string? url = null,
        ProgettoTarget targetProject = ProgettoTarget.NonSpecificato, string? targetNote = null,
        string? notes = null, string? origin = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainValidationException("Nome call obbligatorio");
        CheckMonth(apertureFromMonth); CheckMonth(apertureToMonth);
        return new CallRicorrente
        {
            Name = name.Trim(), Category = category, ApertureText = apertureText,
            Recurrence = recurrence, IsEstimate = isEstimate,
            ApertureFromMonth = apertureFromMonth, ApertureToMonth = apertureToMonth,
            Url = url, TargetProject = targetProject, TargetNote = targetNote, Notes = notes, Origin = origin,
            Reliability = Reliability.DaVerificare, VerifiedAt = null,
        };
    }

    public void LinkDataSource(int? dataSourceId) => DataSourceId = dataSourceId;

    public void RecordCheck(DateTime now, bool changed)
    {
        LastCheckedAt = Utc(now);
        if (changed) LastChangeDetectedAt = Utc(now);
    }

    public void Update(string? apertureText, string? notes, Reliability? reliability, DateTime? verifiedAt)
    {
        if (apertureText is not null) ApertureText = apertureText;
        if (notes is not null) Notes = notes;
        if (reliability is { } r) Reliability = r;
        if (verifiedAt is { } v) VerifiedAt = Utc(v);
    }

    private static void CheckMonth(int? m)
    {
        if (m is < 1 or > 12) throw new DomainValidationException("Mese di apertura fuori intervallo (1-12)");
    }

    private static DateTime Utc(DateTime d) => d.Kind == DateTimeKind.Utc ? d : DateTime.SpecifyKind(d, DateTimeKind.Utc);
}
