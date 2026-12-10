using System.Runtime.CompilerServices;
using CastingRadar.Application.Connectors;
using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Infrastructure.Connectors.Legacy;

/// <summary>
/// Adattatore dei flussi bandi storici (design §4.1): sostituisce i cicli di ScrapeBandiPhaseOneHandler.
/// Per la fonte: se esiste un <see cref="IBandoScraperStrategy"/> con SourceName uguale al Name lo invoca; altrimenti
/// Category senza "P3" usa lo scraper generico dei teatri, con "P3" lo scraper dei link curati. Gli scraper non
/// cambiano logica; gli errori mantengono il testo storico (es. "HTTP 404", "Timeout", "Endpoint non raggiungibile").
/// Nessun seed: le righe legacy sono create dalle migrazioni e dall'API (/api/bandi/sources/curated).
/// </summary>
public sealed class LegacyBandoConnector(
    IEnumerable<IBandoScraperStrategy> scrapers,
    IGenericTeatroBandoScraper genericScraper,
    CuratedLinksBandoScraper curatedScraper) : IDataSourceConnector
{
    private const int MaxErrorLength = 200;

    public string ConnectorType => LegacyConnectorTypes.Bando;
    public DataSourceKind Kind => DataSourceKind.Bando;
    public ConnectorOutputs Outputs => ConnectorOutputs.Bando;
    public IReadOnlyList<DataSourceSeed> Seeds { get; } = [];

    public void ValidateOptions(string? optionsJson) { }

    public async IAsyncEnumerable<ConnectorItem> FetchAsync(
        ConnectorContext ctx, [EnumeratorCancellation] CancellationToken ct)
    {
        var info = ctx.Source;
        if (string.IsNullOrWhiteSpace(info.BaseUrl))
            throw new ConnectorException(ConnectorFailureKind.Config, "BaseUrl mancante");

        var scraper = scrapers.FirstOrDefault(s => string.Equals(s.SourceName, info.Name, StringComparison.OrdinalIgnoreCase));
        var registered = scraper is not null;
        IReadOnlyList<ScrapedBandoItem> items;

        if (scraper is not null)
        {
            var result = await scraper.ScrapeAsync(ToEntity(info), ct);
            if (result.Error is not null)
                throw new ConnectorException(KindOf(result.Error), result.Error);
            items = result.Items;
        }
        else
        {
            items = await FetchUnregisteredAsync(ctx, info, ct);
        }

        foreach (var item in items)
        {
            yield return new BandoCandidate(
                Title: item.Title,
                SourceUrl: item.SourceUrl,
                BodyText: item.BodyText,
                IssuerName: item.IssuerName ?? (registered ? null : info.Name),
                ApplicationUrl: item.ApplicationUrl,
                PublishedAt: item.PublishedAt,
                Deadline: item.Deadline,
                Location: item.Location);
        }
    }

    private async Task<IReadOnlyList<ScrapedBandoItem>> FetchUnregisteredAsync(
        ConnectorContext ctx, DataSourceInfo info, CancellationToken ct)
    {
        try
        {
            // Teatri/fondazioni (P2) usano lo scraper generico (prova percorsi noti); le fonti curate P3 il fallback a link.
            if (!(info.Category ?? string.Empty).Contains("P3", StringComparison.OrdinalIgnoreCase))
                return (await genericScraper.ScrapeForSourceAsync(ToEntity(info), ct)).ToList();
            return await curatedScraper.ScrapeAsync(info, ctx.Http, ct);
        }
        catch (ConnectorException) { throw; }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (HttpRequestException ex)
        {
            var msg = ex.StatusCode.HasValue ? $"HTTP {(int)ex.StatusCode}" : "Endpoint non raggiungibile";
            ctx.Logger.LogWarning("Unregistered source {Source} HTTP error: {Msg}", info.Name, msg);
            throw new ConnectorException(ConnectorFailureKind.Http, msg, ex);
        }
        catch (Exception ex)
        {
            ctx.Logger.LogError(ex, "Unregistered source {Source} error", info.Name);
            var msg = ex.Message.Length > MaxErrorLength ? ex.Message[..MaxErrorLength] : ex.Message;
            throw new ConnectorException(ConnectorFailureKind.Parse, msg, ex);
        }
    }

    private static ConnectorFailureKind KindOf(string error) =>
        error == "Timeout" ? ConnectorFailureKind.Timeout
        : error.StartsWith("HTTP ", StringComparison.Ordinal) || error == "Endpoint non raggiungibile" ? ConnectorFailureKind.Http
        : ConnectorFailureKind.Parse;

    /// <summary>Gli scraper storici leggono solo Name/BaseUrl: copia transitoria dalla snapshot della fonte.</summary>
    private static DataSource ToEntity(DataSourceInfo info) =>
        DataSource.CreateBando(info.Name, info.Category ?? string.Empty, info.BaseUrl!, info.Priority, info.IsOfficial, true, info.Regione);
}
