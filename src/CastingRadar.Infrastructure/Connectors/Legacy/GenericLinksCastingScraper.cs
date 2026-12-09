using System.Net;
using System.Text.RegularExpressions;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Infrastructure.Connectors.Legacy;

/// <summary>
/// Scraper generico per fonti casting senza strategia dedicata: estrae link con titolo (h1-h6/strong/span)
/// dalla pagina BaseUrl. Logica (regex, tetto 20 link) spostata senza modifiche da ScrapeAllSourcesHandler;
/// la rete passa dal fetcher educato invece di un client locale.
/// </summary>
public sealed class GenericLinksCastingScraper
{
    internal const int MaxLinks = 20;

    private static readonly Regex LinkPattern = new(
        @"<a\s[^>]*href=[""']([^""']+)[""'][^>]*>\s*<(?:h[1-6]|strong|span)[^>]*>([^<]{5,120})</(?:h[1-6]|strong|span)>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public async Task<IReadOnlyList<CastingCall>> ScrapeAsync(
        DataSourceInfo source, IPoliteFetcher http, CancellationToken ct)
    {
        var response = await http.GetAsync(new Uri(source.BaseUrl!), null, ct);
        if (!response.IsSuccess)
            throw new ConnectorException(ConnectorFailureKind.Http, $"HTTP {response.StatusCode}");
        return Extract(source, response.Body ?? string.Empty);
    }

    internal static IReadOnlyList<CastingCall> Extract(DataSourceInfo source, string html)
    {
        var results = new List<CastingCall>();
        var baseUri = new Uri(source.BaseUrl!);

        foreach (var m in LinkPattern.Matches(html).Cast<Match>().Take(MaxLinks))
        {
            var rawLink = m.Groups[1].Value;
            var title = WebUtility.HtmlDecode(m.Groups[2].Value).Trim();
            if (string.IsNullOrWhiteSpace(title)) continue;

            var link = rawLink.StartsWith("http") ? rawLink : new Uri(baseUri, rawLink).ToString();

            results.Add(CastingCall.Create(
                title: title,
                description: string.Empty,
                sourceUrl: link,
                sourceName: source.Name,
                type: CastingType.Altro,
                region: source.Region));
        }

        return results;
    }
}
