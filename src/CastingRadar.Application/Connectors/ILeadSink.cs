using CastingRadar.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Application.Connectors;

/// <summary>
/// Confine tra connettori e CRM. I connettori non conoscono CrmOrganization.
/// Contratto per l'implementazione (CrmLeadSink, modulo CRM): match per CF normalizzato poi nome+comune
/// (<see cref="LeadKey"/>); crea con Reliability=DaVerificare; fonde solo campi vuoti senza mai sovrascrivere
/// modifiche umane; stesso nome+comune ma CF diverso = Conflict; idempotente; puo' rifiutare persone fisiche (Skipped).
/// </summary>
public interface ILeadSink
{
    /// <summary>Un risultato per ogni sottomissione, stesso ordine.</summary>
    Task<IReadOnlyList<LeadUpsertResult>> UpsertManyAsync(
        IReadOnlyList<LeadSubmission> leads, CancellationToken ct = default);
}

public sealed record LeadSubmission(LeadCandidate Candidate, LeadProvenance Provenance);

public sealed record LeadProvenance(
    int DataSourceId, string DataSourceName, string? SourceUrl, DateTime FetchedAt,
    Reliability Reliability, DateTime? VerifiedAt, string? LicenseName);

public enum LeadOutcome { Created, Merged, Skipped, Conflict }

public sealed record LeadUpsertResult(
    LeadOutcome Outcome,
    /// <summary>Id opaco dell'organizzazione nel CRM.</summary>
    string? OrganizationRef,
    string? Message);

/// <summary>Registra e conta, non persiste. Permette ai connettori di funzionare prima del CRM.</summary>
public sealed class NullLeadSink(ILogger<NullLeadSink> logger) : ILeadSink
{
    private int _received;
    public int Received => Volatile.Read(ref _received);

    public Task<IReadOnlyList<LeadUpsertResult>> UpsertManyAsync(
        IReadOnlyList<LeadSubmission> leads, CancellationToken ct = default)
    {
        Interlocked.Add(ref _received, leads.Count);
        logger.LogInformation("NullLeadSink: {Count} lead ricevuti (non persistiti)", leads.Count);
        IReadOnlyList<LeadUpsertResult> results = leads
            .Select(_ => new LeadUpsertResult(LeadOutcome.Skipped, null, "Nessun CRM collegato (NullLeadSink)"))
            .ToList();
        return Task.FromResult(results);
    }
}
