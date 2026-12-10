using System.Net;
using System.Text.RegularExpressions;
using CastingRadar.Application.Connectors;
using CastingRadar.Application.Interfaces;
using CastingRadar.Application.Scoring;

namespace CastingRadar.Infrastructure.Connectors.Legacy;

/// <summary>
/// Scraper di ripiego per le fonti curate (P3): estrae dalla pagina i link che sembrano bandi artistici, visita i
/// dettagli e tiene solo quelli con scadenza o PDF. Logica spostata dal handler storico (limiti 120 link / 20 pagine);
/// la rete passa dal fetcher cortese della fonte (robots, rate limit, User-Agent per policy).
/// </summary>
public sealed class CuratedLinksBandoScraper(IBandoScorer scorer)
{
    internal const int MaxLinks = 120;
    internal const int MaxPages = 20;

    internal bool LooksCuratedAndArtistic(string title) => scorer.LooksCuratedAndArtistic(title);

    public async Task<IReadOnlyList<ScrapedBandoItem>> ScrapeAsync(DataSourceInfo source, IPoliteFetcher http, CancellationToken ct)
    {
        var html = await GetBodyAsync(http, new Uri(source.BaseUrl!), ct);
        var baseUri = new Uri(source.BaseUrl!);
        var candidates = new List<(string Title, string PageUrl)>();

        var linkMatches = Regex.Matches(
            html,
            @"<a\s[^>]*href=[""']([^""']+)[""'][^>]*>(.*?)</a>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);

        foreach (Match match in linkMatches.Cast<Match>().Take(MaxLinks))
        {
            var rawLink = match.Groups[1].Value;
            if (rawLink.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) continue;

            var linkText = WebUtility.HtmlDecode(Regex.Replace(match.Groups[2].Value, "<.*?>", " "));
            var title = BandoClassifier.CleanText(linkText);

            if (string.IsNullOrWhiteSpace(title) || title.Contains('@') || !LooksCuratedAndArtistic(title)) continue;

            string? absoluteLink = null;
            if (Uri.TryCreate(rawLink, UriKind.Absolute, out var abs)
                && (abs.Scheme == Uri.UriSchemeHttp || abs.Scheme == Uri.UriSchemeHttps))
                absoluteLink = abs.ToString();
            else if (Uri.TryCreate(baseUri, rawLink, out var rel)
                && (rel.Scheme == Uri.UriSchemeHttp || rel.Scheme == Uri.UriSchemeHttps))
                absoluteLink = rel.ToString();

            if (absoluteLink is not null)
                candidates.Add((title, absoluteLink));
        }

        var results = new List<ScrapedBandoItem>();
        foreach (var (title, pageUrl) in candidates.DistinctBy(c => c.PageUrl, StringComparer.OrdinalIgnoreCase).Take(MaxPages))
        {
            var bodyText = title;
            DateTime? deadline = null;
            string? pdfUrl = null;

            try
            {
                var detailHtml = await GetBodyAsync(http, new Uri(pageUrl), ct);

                // Extract text (simple regex strip: no AngleSharp in this scraper)
                bodyText = BandoClassifier.CleanText(Regex.Replace(detailHtml, "<.*?>", " "));

                // Deadline from body text
                deadline = ExtractDeadlineFromText(bodyText);

                // PDF link in detail page
                var pdfMatch = Regex.Match(detailHtml,
                    @"href=[""']([^""']+\.pdf)[""']",
                    RegexOptions.IgnoreCase);
                if (pdfMatch.Success)
                {
                    var raw = pdfMatch.Groups[1].Value;
                    if (Uri.TryCreate(raw, UriKind.Absolute, out var pAbs)
                        && (pAbs.Scheme == Uri.UriSchemeHttp || pAbs.Scheme == Uri.UriSchemeHttps))
                        pdfUrl = pAbs.ToString();
                    else if (Uri.TryCreate(new Uri(pageUrl), raw, out var pRel)
                        && (pRel.Scheme == Uri.UriSchemeHttp || pRel.Scheme == Uri.UriSchemeHttps))
                        pdfUrl = pRel.ToString();
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch { /* keep title as body */ }

            // Verifica: scarta candidati con solo match da titolo ma nessun segnale reale (scadenza o PDF)
            if (deadline is null && pdfUrl is null)
                continue;

            results.Add(new ScrapedBandoItem(
                Title: title,
                SourceUrl: pageUrl,
                BodyText: bodyText,
                Deadline: deadline,
                ApplicationUrl: pdfUrl,
                IssuerName: source.Name));
        }

        return results;
    }

    private static async Task<string> GetBodyAsync(IPoliteFetcher http, Uri url, CancellationToken ct)
    {
        var response = await http.GetAsync(url, ct: ct);
        if (!response.IsSuccess)
            throw new ConnectorException(ConnectorFailureKind.Http, $"HTTP {response.StatusCode}");
        // Un PDF/binario non e' HTML: niente testo (il link al PDF viene gia' preso dalla pagina di dettaglio).
        var contentType = response.GetHeader("Content-Type");
        if (contentType is not null
            && (contentType.Contains("pdf", StringComparison.OrdinalIgnoreCase)
                || contentType.Contains("octet-stream", StringComparison.OrdinalIgnoreCase)
                || contentType.Contains("zip", StringComparison.OrdinalIgnoreCase)
                || contentType.Contains("officedocument", StringComparison.OrdinalIgnoreCase)
                || contentType.Contains("msword", StringComparison.OrdinalIgnoreCase)
                || contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                || contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)
                || contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase)))
            throw new ConnectorException(ConnectorFailureKind.Parse, $"Contenuto non testuale ({contentType})");
        if (response.Body is { } b && b.StartsWith("%PDF-", StringComparison.Ordinal))
            throw new ConnectorException(ConnectorFailureKind.Parse, "Contenuto PDF");
        return response.Body ?? string.Empty;
    }

    /// <summary>Estrattore di scadenza (IT/EN) del flusso curato: logica copiata senza modifiche dal handler storico.</summary>
    internal static DateTime? ExtractDeadlineFromText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var itCulture = System.Globalization.CultureInfo.GetCultureInfo("it-IT");
        var patterns = new[]
        {
            @"(?:entro(?:\s+e\s+non\s+oltre)?(?:\s+il)?|non\s+oltre(?:\s+il)?|scadenza[:\s]+|termine[:\s]+|scade(?:\s+il)?)\s*(?<date>\d{1,2}[/.\-]\d{1,2}[/.\-]\d{2,4}|\d{1,2}\s+[A-Za-zÀ-ÿ]+\s+\d{4})",
            @"(?<date>\d{1,2}\s+(?:gennaio|febbraio|marzo|aprile|maggio|giugno|luglio|agosto|settembre|ottobre|novembre|dicembre)\s+\d{4})",
        };

        foreach (var pattern in patterns)
        {
            var match = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
            if (!match.Success) continue;

            var raw = Regex.Replace(match.Groups["date"].Value.Trim(), @"[/.]", "-");
            if (DateTime.TryParse(raw, itCulture, System.Globalization.DateTimeStyles.AssumeLocal, out var d)
                && d.Year >= 2020 && d.Year <= 2035)
                return d;
            if (DateTime.TryParseExact(raw, ["d-M-yyyy", "dd-MM-yyyy"],
                itCulture, System.Globalization.DateTimeStyles.AssumeLocal, out var d2)
                && d2.Year >= 2020 && d2.Year <= 2035)
                return d2;
        }

        var enCulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        var enPatterns = new[]
        {
            @"(?:deadline|apply\s+by|closes?\s+on|closing\s+date|due\s+by|submission\s+deadline)[:\s]+(?<date>\d{1,2}[/.\-]\d{1,2}[/.\-]\d{2,4}|\d{1,2}\s+[A-Za-z]+\s+\d{4}|[A-Za-z]+\s+\d{1,2},?\s+\d{4})",
            @"(?<date>\d{1,2}\s+(?:January|February|March|April|May|June|July|August|September|October|November|December)\s+\d{4}|(?:January|February|March|April|May|June|July|August|September|October|November|December)\s+\d{1,2},?\s+\d{4})",
        };

        foreach (var pattern in enPatterns)
        {
            var match = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
            if (!match.Success) continue;

            var raw = match.Groups["date"].Value.Trim();
            if (DateTime.TryParse(raw, enCulture, System.Globalization.DateTimeStyles.AssumeLocal, out var d)
                && d.Year >= 2020 && d.Year <= 2035)
                return d;

            var normalized = Regex.Replace(raw, @"[/.]", "-");
            if (DateTime.TryParseExact(normalized, ["d-M-yyyy", "dd-MM-yyyy", "M-d-yyyy", "MM-dd-yyyy"],
                enCulture, System.Globalization.DateTimeStyles.AssumeLocal, out var d2)
                && d2.Year >= 2020 && d2.Year <= 2035)
                return d2;
        }

        return null;
    }
}
