using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Entities;

/// <summary>Proposta economica di un'opportunita': una riga per versione. Nessun importo e' mai predefinito.</summary>
public class EconomicProposal
{
    public Guid Id { get; private set; }
    public Guid OpportunityId { get; private set; }
    /// <summary>Numero di versione progressivo per opportunita' (1, 2, ...).</summary>
    public int Version { get; private set; }
    /// <summary>Importo proposto (facoltativo: null = "da definire").</summary>
    public decimal? Amount { get; private set; }
    public string Currency { get; private set; } = "EUR";
    public ProposalStatus Status { get; private set; }
    /// <summary>Condizioni / descrizione della proposta (testo libero).</summary>
    public string? Terms { get; private set; }
    public DateTime? SentAt { get; private set; }
    public DateTime? ValidUntil { get; private set; }
    public string? Notes { get; private set; }
    public string? OwnerId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private EconomicProposal() { }

    public static EconomicProposal Create(Guid opportunityId, int version, decimal? amount, ProposalStatus status,
        string? terms, DateTime? sentAt, DateTime? validUntil, string? notes, string? currency = null, string? ownerId = null)
    {
        if (version < 1) throw new DomainValidationException("Versione non valida.");
        var p = new EconomicProposal
        {
            Id = Guid.NewGuid(), OpportunityId = opportunityId, Version = version,
            OwnerId = CrmText.Norm(ownerId), CreatedAt = DateTime.UtcNow,
        };
        p.Update(amount, status, terms, sentAt, validUntil, notes, currency);
        return p;
    }

    public void Update(decimal? amount, ProposalStatus status, string? terms, DateTime? sentAt, DateTime? validUntil,
        string? notes, string? currency = null)
    {
        if (amount is < 0) throw new DomainValidationException("Importo non valido.");
        var cur = CrmText.Norm(currency)?.ToUpperInvariant() ?? Currency;
        if (cur.Length != 3) throw new DomainValidationException("Valuta non valida (codice a 3 lettere).");
        Amount = amount;
        Currency = cur;
        Status = status;
        Terms = CrmText.Norm(terms);
        SentAt = Utc(sentAt) ?? SentAt;
        if (status is ProposalStatus.Inviata && SentAt is null) SentAt = DateTime.UtcNow;
        ValidUntil = Utc(validUntil);
        Notes = CrmText.Norm(notes);
        UpdatedAt = DateTime.UtcNow;
    }

    internal static DateTime? Utc(DateTime? d) => d is null ? null : d.Value.Kind switch
    {
        DateTimeKind.Utc => d,
        DateTimeKind.Local => d.Value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(d.Value, DateTimeKind.Utc),
    };
}
