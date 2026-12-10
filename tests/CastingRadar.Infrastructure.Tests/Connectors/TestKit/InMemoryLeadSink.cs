using CastingRadar.Application.Connectors;

namespace CastingRadar.Infrastructure.Tests.Connectors.TestKit;

/// <summary>
/// ILeadSink in memoria: registra le sottomissioni e implementa il contratto minimo del CRM
/// (idempotente per <see cref="LeadKey"/>: Created al primo invio, Merged ai successivi; persone fisiche Skipped
/// se <see cref="RejectNaturalPersons"/>).
/// </summary>
public sealed class InMemoryLeadSink : ILeadSink
{
    private readonly Dictionary<string, LeadSubmission> _byKey = new();
    private readonly List<LeadSubmission> _all = [];

    public bool RejectNaturalPersons { get; set; } = true;

    /// <summary>Tutte le sottomissioni ricevute, in ordine (duplicati inclusi).</summary>
    public IReadOnlyList<LeadSubmission> Submissions => _all;

    /// <summary>Una voce per chiave di dedup (la prima sottomissione).</summary>
    public IReadOnlyDictionary<string, LeadSubmission> ByKey => _byKey;

    public Task<IReadOnlyList<LeadUpsertResult>> UpsertManyAsync(IReadOnlyList<LeadSubmission> leads, CancellationToken ct = default)
    {
        var results = new List<LeadUpsertResult>(leads.Count);
        foreach (var l in leads)
        {
            _all.Add(l);
            if (RejectNaturalPersons && LeadKey.IsNaturalPerson(l.Candidate.CodiceFiscale))
            {
                results.Add(new LeadUpsertResult(LeadOutcome.Skipped, null, "Persona fisica"));
                continue;
            }
            var key = LeadKey.For(l.Candidate);
            results.Add(_byKey.TryAdd(key, l)
                ? new LeadUpsertResult(LeadOutcome.Created, key, null)
                : new LeadUpsertResult(LeadOutcome.Merged, key, null));
        }
        return Task.FromResult<IReadOnlyList<LeadUpsertResult>>(results);
    }
}
