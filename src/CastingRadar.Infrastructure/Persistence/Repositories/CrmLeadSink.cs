using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CastingRadar.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implementazione CRM di <see cref="ILeadSink"/>. Dedup per codice fiscale normalizzato, poi nome+comune
/// (<see cref="LeadKey"/>). Crea sempre con Reliability=DaVerificare e registra fonte/data/licenza in SourceText e SourceUrl;
/// nella fusione compila solo i campi vuoti. Stesso nome+comune con CF diverso = Conflict (nessuna modifica).
/// I codici fiscali di persona fisica (16 caratteri) vengono sempre scartati (Skipped) e mai salvati.
/// Nessun campo commerciale (email, telefono, ...) viene inventato o dedotto.
/// </summary>
public sealed class CrmLeadSink(CastingRadarDbContext db) : ILeadSink
{
    private sealed record Known(Guid Id, string Name, string? City, string? Cf);

    public async Task<IReadOnlyList<LeadUpsertResult>> UpsertManyAsync(
        IReadOnlyList<LeadSubmission> leads, CancellationToken ct = default)
    {
        // Indice in memoria (solo 4 colonne): la normalizzazione con diacritici non e' esprimibile in SQL.
        var rows = await db.CrmOrganizations.AsNoTracking()
            .Select(o => new Known(o.Id, o.Name, o.City, o.CodiceFiscale)).ToListAsync(ct);
        var byCf = new Dictionary<string, Known>();
        var byName = new Dictionary<string, Known>();
        foreach (var k in rows)
        {
            if (LeadKey.NormalizeCodiceFiscale(k.Cf) is { } cf) byCf.TryAdd(cf, k);
            byName.TryAdd(LeadKey.NameKey(k.Name, k.City), k);
        }

        var results = new List<LeadUpsertResult>(leads.Count);
        var tracked = new Dictionary<Guid, CrmOrganization>();

        async Task<CrmOrganization> Load(Guid id) =>
            tracked.TryGetValue(id, out var o) ? o : tracked[id] = await db.CrmOrganizations.FirstAsync(x => x.Id == id, ct);

        foreach (var sub in leads)
        {
            var c = sub.Candidate;
            if (string.IsNullOrWhiteSpace(c.Denominazione))
            {
                results.Add(new LeadUpsertResult(LeadOutcome.Skipped, null, "Denominazione mancante"));
                continue;
            }
            if (LeadKey.IsNaturalPerson(c.CodiceFiscale))
            {
                results.Add(new LeadUpsertResult(LeadOutcome.Skipped, null, "Persona fisica: scartata"));
                continue;
            }

            var cf = LeadKey.NormalizeCodiceFiscale(c.CodiceFiscale);
            var nameKey = LeadKey.NameKey(c.Denominazione, c.Comune);
            var sourceText = BuildSourceText(sub, c);

            Known? match = null;
            if (cf is not null && byCf.TryGetValue(cf, out var byCfHit)) match = byCfHit;
            else if (byName.TryGetValue(nameKey, out var byNameHit))
            {
                if (cf is not null && LeadKey.NormalizeCodiceFiscale(byNameHit.Cf) is { } other && other != cf)
                {
                    results.Add(new LeadUpsertResult(LeadOutcome.Conflict, byNameHit.Id.ToString(),
                        "Stesso nome e comune ma codice fiscale diverso: da verificare a mano."));
                    continue;
                }
                match = byNameHit;
            }

            if (match is not null)
            {
                var org = await Load(match.Id);
                org.MergeLead(c.Comune, c.Provincia, c.Regione, HttpUrl(c.Website), cf, HttpUrl(c.SourceUrl) ?? HttpUrl(sub.Provenance.SourceUrl), sourceText);
                if (cf is not null) byCf.TryAdd(cf, match with { Cf = cf });
                results.Add(new LeadUpsertResult(LeadOutcome.Merged, org.Id.ToString(), null));
                continue;
            }

            var created = CrmOrganization.Create(
                c.Denominazione, string.IsNullOrWhiteSpace(c.Tipologia) ? null : [c.Tipologia], c.Comune, c.Regione,
                Reliability.DaVerificare, sourceText);
            created.MergeLead(null, c.Provincia, null, HttpUrl(c.Website), cf, HttpUrl(c.SourceUrl) ?? HttpUrl(sub.Provenance.SourceUrl), null);
            db.CrmOrganizations.Add(created);
            tracked[created.Id] = created;
            var known = new Known(created.Id, created.Name, created.City, cf);
            byName.TryAdd(nameKey, known);
            if (cf is not null) byCf.TryAdd(cf, known);
            results.Add(new LeadUpsertResult(LeadOutcome.Created, created.Id.ToString(), null));
        }

        await db.SaveChangesAsync(ct);
        return results;
    }

    internal static string? HttpUrl(string? v) =>
        Uri.TryCreate(v?.Trim(), UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps)
            ? v!.Trim() : null;

    private static string BuildSourceText(LeadSubmission sub, LeadCandidate c)
    {
        var p = sub.Provenance;
        var text = $"Fonte: {p.DataSourceName}" + (string.IsNullOrWhiteSpace(p.LicenseName) ? "" : $" ({p.LicenseName})")
            + $", rilevato il {p.FetchedAt:yyyy-MM-dd}. Da verificare.";
        var signals = (c.Signals ?? []).Take(3).Select(s => s.Reference is null ? s.Type : $"{s.Type} {s.Reference}").ToList();
        return signals.Count == 0 ? text : text + " Segnali: " + string.Join("; ", signals) + ".";
    }
}
