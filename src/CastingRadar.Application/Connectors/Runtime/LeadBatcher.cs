using System.Text.Json;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Connectors.Runtime;

/// <summary>
/// Aggrega i lead del run per chiave (<see cref="LeadKey"/>), fonde i segnali dello stesso ente e li invia al
/// <see cref="ILeadSink"/> a lotti. Scarta le persone fisiche (CF di 16 caratteri) salvo allowNaturalPersons.
/// </summary>
public sealed class LeadBatcher(ILeadSink sink)
{
    public const int BatchSize = 200;

    private readonly Dictionary<string, LeadCandidate> _byKey = new();
    private DataSource _source = null!;
    private bool _allowNaturalPersons;

    public int Accepted { get; private set; }
    public int Created { get; private set; }
    public int Merged { get; private set; }
    public int Skipped { get; private set; }

    public void Begin(DataSource source)
    {
        _source = source;
        _allowNaturalPersons = ReadAllowNaturalPersons(source.OptionsJson);
        _byKey.Clear();
        Accepted = Created = Merged = Skipped = 0;
    }

    public void Add(LeadCandidate c)
    {
        if (string.IsNullOrWhiteSpace(c.Denominazione)) { Skipped++; return; }
        if (!_allowNaturalPersons && LeadKey.IsNaturalPerson(c.CodiceFiscale)) { Skipped++; return; }

        // CF di formato errato: azzerato, si usa il fallback nome+comune.
        var cf = LeadKey.NormalizeCodiceFiscale(c.CodiceFiscale);
        var normalized = c with { CodiceFiscale = cf };
        var key = LeadKey.For(normalized);
        Accepted++;
        if (_byKey.TryGetValue(key, out var existing))
        {
            var signals = (existing.Signals ?? []).Concat(normalized.Signals ?? []).ToList();
            _byKey[key] = existing with
            {
                Signals = signals,
                CodiceFiscale = existing.CodiceFiscale ?? normalized.CodiceFiscale,
                Comune = existing.Comune ?? normalized.Comune,
                Provincia = existing.Provincia ?? normalized.Provincia,
                Regione = existing.Regione ?? normalized.Regione,
                Website = existing.Website ?? normalized.Website,
                Tipologia = existing.Tipologia ?? normalized.Tipologia,
                SourceUrl = existing.SourceUrl ?? normalized.SourceUrl,
            };
        }
        else
        {
            _byKey[key] = normalized;
        }
    }

    /// <summary>Invia tutto al sink a lotti. Da chiamare a fine run.</summary>
    public async Task FlushAsync(DateTime fetchedAt, CancellationToken ct)
    {
        var all = _byKey.Values.ToList();
        _byKey.Clear();
        foreach (var chunk in all.Chunk(BatchSize))
        {
            var submissions = chunk.Select(c => new LeadSubmission(c, new LeadProvenance(
                _source.Id, _source.Name, c.SourceUrl ?? _source.BaseUrl, fetchedAt,
                Reliability.DaVerificare, null, _source.LicenseName))).ToList();
            var results = await sink.UpsertManyAsync(submissions, ct);
            foreach (var r in results)
            {
                switch (r.Outcome)
                {
                    case LeadOutcome.Created: Created++; break;
                    case LeadOutcome.Merged: Merged++; break;
                    default: Skipped++; break;
                }
            }
        }
    }

    private static bool ReadAllowNaturalPersons(string? optionsJson)
    {
        if (string.IsNullOrWhiteSpace(optionsJson)) return false;
        try
        {
            using var doc = JsonDocument.Parse(optionsJson);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("allowNaturalPersons", out var p)
                && p.ValueKind == JsonValueKind.True;
        }
        catch (JsonException) { return false; }
    }
}
