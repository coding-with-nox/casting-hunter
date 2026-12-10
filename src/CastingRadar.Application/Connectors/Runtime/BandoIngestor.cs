using System.Text.Json;
using CastingRadar.Application.Interfaces;
using CastingRadar.Application.Scoring;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Connectors.Runtime;

/// <summary>
/// Pipeline comune dei bandi (design §3.3): normalizzazione, esclusioni utente, scoring, dedup (ContentHash e
/// (DataSourceId, ExternalId)), persistenza con provenienza. Scoped: una sessione per run (<see cref="BeginAsync"/>).
/// </summary>
public sealed class BandoIngestor(
    IBandoRepository bandi,
    IBandoKeywordExclusionRepository exclusions,
    IBandoEvaluator evaluator)
{
    private DataSource _source = null!;
    private DateTime _fetchedAt;
    private Destinatario? _defaultDestinatario;
    private string[] _exclusionWords = [];
    private readonly HashSet<string> _seenHashes = [];
    private readonly HashSet<string> _seenExternal = [];

    public int Eligible { get; private set; }
    public int New { get; private set; }
    public int Skipped { get; private set; }

    public async Task BeginAsync(DataSource source, DateTime fetchedAt, CancellationToken ct)
    {
        _source = source;
        _fetchedAt = fetchedAt;
        _defaultDestinatario = ReadDefaultDestinatario(source.OptionsJson);
        _exclusionWords = (await exclusions.GetAllAsync(ct)).Select(e => e.Word.ToLowerInvariant()).ToArray();
        _seenHashes.Clear();
        _seenExternal.Clear();
        Eligible = New = Skipped = 0;
    }

    public async Task IngestAsync(BandoCandidate c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(c.Title) || !IsAbsoluteHttp(c.SourceUrl))
        {
            Skipped++;
            return;
        }

        var ev = evaluator.Evaluate(_source, c);

        var searchable = $"{ev.Title} {ev.BodyText}".ToLowerInvariant();
        if (_exclusionWords.Any(w => searchable.Contains(w)))
        {
            Skipped++;
            return;
        }

        if (ev.IsArtistic) Eligible++;

        var externalId = string.IsNullOrWhiteSpace(c.ExternalId) ? null : c.ExternalId.Trim();
        var bando = Bando.Create(
            title: ev.Title,
            issuerName: ev.IssuerName,
            issuerType: ev.IssuerType,
            sourceName: _source.Name,
            sourceUrl: c.SourceUrl.Trim(),
            bodyText: ev.BodyText,
            isPublic: ev.IsPublic,
            confidenceScore: ev.Confidence,
            status: ev.Status,
            applicationUrl: IsAbsoluteHttp(c.ApplicationUrl) ? c.ApplicationUrl : null,
            publishedAt: c.PublishedAt,
            deadline: c.Deadline,
            location: c.Location,
            discipline: ev.Discipline,
            role: ev.Role,
            dataSourceId: _source.Id,
            externalId: externalId,
            fetchedAt: _fetchedAt,
            destinatario: c.Destinatario ?? _defaultDestinatario
                ?? (Enum.TryParse<Destinatario>(ev.DefaultDestinatario, true, out var profileDest) ? profileDest : null),
            verificationStatus: Reliability.DaVerificare,
            verifiedAt: null);

        if (!_seenHashes.Add(bando.ContentHash)
            || (externalId is not null && !_seenExternal.Add(externalId))
            || await bandi.ExistsByHashAsync(bando.ContentHash, ct)
            || (externalId is not null && await bandi.ExistsByExternalIdAsync(_source.Id, externalId, ct)))
        {
            Skipped++;
            return;
        }

        await bandi.AddAsync(bando, ct);
        New++;
    }

    private static bool IsAbsoluteHttp(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps);

    /// <summary>Legge solo "defaultDestinatario" (le opzioni complete le valida il connettore).</summary>
    internal static Destinatario? ReadDefaultDestinatario(string? optionsJson)
    {
        if (string.IsNullOrWhiteSpace(optionsJson)) return null;
        try
        {
            using var doc = JsonDocument.Parse(optionsJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("defaultDestinatario", out var p)
                && p.ValueKind == JsonValueKind.String
                && Enum.TryParse<Destinatario>(p.GetString(), true, out var d))
                return d;
        }
        catch (JsonException) { }
        return null;
    }
}
