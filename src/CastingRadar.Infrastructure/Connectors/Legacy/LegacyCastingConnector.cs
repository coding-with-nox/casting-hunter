using System.Runtime.CompilerServices;
using CastingRadar.Application.Connectors;
using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using CastingRadar.Domain.ValueObjects;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Infrastructure.Connectors.Legacy;

/// <summary>
/// Adattatore dei casting legacy (design §4.1). Per Name cerca una <see cref="ICastingScraperStrategy"/>
/// (rispetta IsEnabled); altrimenti, se BaseUrl e' valorizzato, usa <see cref="GenericLinksCastingScraper"/>.
/// Filtro da CastingRadar:DefaultFilter. Nessun seed: le righe le crea il DataSourceSeeder dalle strategie.
/// </summary>
public sealed class LegacyCastingConnector(
    IEnumerable<ICastingScraperStrategy> scrapers, IConfiguration? configuration = null) : IDataSourceConnector
{
    public string ConnectorType => LegacyConnectorTypes.Casting;
    public DataSourceKind Kind => DataSourceKind.Casting;
    public ConnectorOutputs Outputs => ConnectorOutputs.Casting;
    public IReadOnlyList<DataSourceSeed> Seeds { get; } = [];

    public void ValidateOptions(string? optionsJson) { }

    public async IAsyncEnumerable<ConnectorItem> FetchAsync(
        ConnectorContext ctx, [EnumeratorCancellation] CancellationToken ct)
    {
        var scraper = scrapers.FirstOrDefault(s => s.SourceName.Equals(ctx.Source.Name, StringComparison.OrdinalIgnoreCase));
        IEnumerable<CastingCall> calls;

        if (scraper is not null)
        {
            if (!scraper.IsEnabled) yield break;
            ctx.Logger.LogInformation("Scraping {Source}...", ctx.Source.Name);
            calls = await scraper.ScrapeAsync(BuildFilter(), ct);
        }
        else if (!string.IsNullOrWhiteSpace(ctx.Source.BaseUrl))
        {
            ctx.Logger.LogInformation("Scraping generic source {Source} at {Url}...", ctx.Source.Name, ctx.Source.BaseUrl);
            calls = await new GenericLinksCastingScraper().ScrapeAsync(ctx.Source, ctx.Http, ct);
        }
        else
        {
            throw new ConnectorException(ConnectorFailureKind.Config,
                $"Fonte casting '{ctx.Source.Name}' senza scraper dedicato e senza URL");
        }

        foreach (var call in calls)
            yield return new CastingCandidate(call);
    }

    private ScraperFilter BuildFilter()
    {
        if (configuration is null) return ScraperFilter.Default;
        var section = configuration.GetSection("CastingRadar:DefaultFilter");
        return ScraperFilter.Default with
        {
            OnlyPaid = section.GetValue<bool>("OnlyPaid"),
            GenderFilter = section.GetValue<string>("GenderFilter"),
        };
    }
}
