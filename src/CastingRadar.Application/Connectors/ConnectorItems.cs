using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Connectors;

/// <summary>Output di un connettore. Il connettore e' un produttore puro: non scrive su DB.</summary>
public abstract record ConnectorItem;

/// <summary>Superset di ScrapedBandoItem. Date convertite in UTC da Bando.Create; HTML gia' in testo (a carico del connettore).</summary>
public sealed record BandoCandidate(
    string Title, string SourceUrl, string BodyText,
    string? ExternalId = null, string? IssuerName = null, string? ApplicationUrl = null,
    DateTime? PublishedAt = null, DateTime? Deadline = null, string? Location = null,
    Destinatario? Destinatario = null, string? Discipline = null, string? Role = null,
    string? IssuerType = null) : ConnectorItem;

/// <summary>Ente da proporre come lead al CRM. Nessun contatto (email/telefono) per costruzione.</summary>
public sealed record LeadCandidate(
    string Denominazione, string? CodiceFiscale, string? Comune, string? Provincia, string? Regione,
    string? SourceUrl, string? Website = null, string? Tipologia = null,
    string? ExternalId = null, string? OriginRef = null,
    IReadOnlyList<LeadSignal>? Signals = null) : ConnectorItem;

/// <summary>Motivo per cui un ente e' un lead, es. Type="GaraSpettacolo", Reference=CIG.</summary>
public sealed record LeadSignal(string Type, string Description, string? Reference, DateTime? Date);

/// <summary>Rilievo di cambio pagina. IsBaseline=true al primo rilievo (nessun evento).</summary>
public sealed record PageChange(
    string Url, string? PreviousHash, string NewHash, string? Title, bool IsBaseline) : ConnectorItem;

/// <summary>Solo per l'adattatore legacy-casting.</summary>
public sealed record CastingCandidate(CastingCall Call) : ConnectorItem;

/// <summary>Persistito dal runner in DataSource.StateJson (ultimo file elaborato, hash, ETag, ...).</summary>
public sealed record ConnectorCheckpoint(string StateJson) : ConnectorItem;
