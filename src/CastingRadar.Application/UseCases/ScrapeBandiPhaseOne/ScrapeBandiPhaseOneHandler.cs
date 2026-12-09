using System.Text.RegularExpressions;
using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using Microsoft.Extensions.Logging;
using System.Net;

namespace CastingRadar.Application.UseCases.ScrapeBandiPhaseOne;

public class ScrapeBandiPhaseOneHandler(
    IEnumerable<IBandoScraperStrategy> scrapers,
    IBandoRepository bandoRepository,
    IBandoSourceRepository sourceRepository,
    ILogger<ScrapeBandiPhaseOneHandler> logger,
    IGenericTeatroBandoScraper? genericScraper = null,
    IBandoKeywordExclusionRepository? exclusionRepository = null)
{
    private static readonly Dictionary<string, decimal> HighSignalKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["audizione"] = 0.18m,
        ["audizioni"] = 0.18m,
        ["casting"] = 0.18m,
        ["attore"] = 0.18m,
        ["attrice"] = 0.18m,
        ["artista del coro"] = 0.20m,
        ["orchestra"] = 0.18m,
        ["cantante"] = 0.16m,
        ["danzatore"] = 0.18m,
        ["danzatrice"] = 0.18m,
        ["ballerino"] = 0.16m,
        ["ballerina"] = 0.16m,
        ["performer"] = 0.16m,
        ["maestro collaboratore"] = 0.18m,
        ["strumentista"] = 0.16m,
        ["actor"] = 0.18m,
        ["actress"] = 0.18m,
        ["dancer"] = 0.18m
    };

    private static readonly Dictionary<string, decimal> MediumSignalKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["coro"] = 0.09m,
        ["musicista"] = 0.08m,
        ["soprano"] = 0.08m,
        ["tenore"] = 0.08m,
        ["baritono"] = 0.08m,
        ["danza"] = 0.08m,
        ["mimo"] = 0.08m,
        ["regista"] = 0.08m,
        ["scuola per attori"] = 0.08m,
        ["selezione artistica"] = 0.08m,
        ["violino"] = 0.06m,
        ["viola"] = 0.06m,
        ["violoncello"] = 0.06m,
        ["contrabbasso"] = 0.06m,
        ["flauto"] = 0.06m,
        ["oboe"] = 0.06m,
        ["clarinetto"] = 0.06m,
        ["fagotto"] = 0.06m,
        ["corno"] = 0.06m,
        ["tromba"] = 0.06m,
        ["trombone"] = 0.06m,
        ["arpa"] = 0.06m,
        ["percussioni"] = 0.06m,
        ["teatro"] = 0.06m,
        ["singer"] = 0.08m,
        ["musician"] = 0.08m,
        ["choir"] = 0.08m
    };

    private static readonly Dictionary<string, decimal> ReviewPenaltyKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["amministrativo"] = 0.22m,
        ["amministrativa"] = 0.22m,
        ["contabile"] = 0.20m,
        ["ragioneria"] = 0.22m,
        ["biglietteria"] = 0.22m,
        ["segreteria"] = 0.18m,
        ["portierato"] = 0.18m,
        ["custode"] = 0.18m,
        ["manutenzione"] = 0.18m,
        ["fonico"] = 0.15m,
        ["tecnico luci"] = 0.18m,
        ["macchinista"] = 0.18m,
        ["sarta"] = 0.14m,
        ["truccatore"] = 0.14m,
        ["parrucchiere"] = 0.14m
    };

    private static readonly string[] HardExcludedKeywords =
    [
        "fornitura", "forniture", "appalto", "appalti", "gara", "gare", "ict",
        "informatico", "developer", "hr", "risorse umane", "software", "sistemista"
    ];

    public Task<BandoScrapeResult> HandleAsync(CancellationToken ct = default) =>
        HandleAsync(1, 4, "P1", ct);

    public async Task<BandoScrapeResult> HandleAsync(int minPriority, int maxPriority, string? categoryPrefix = null, CancellationToken ct = default)
    {
        var userExclusions = exclusionRepository is not null
            ? (await exclusionRepository.GetAllAsync(ct)).Select(e => e.Word).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var enabledSources = (await sourceRepository.GetAllAsync(ct))
            .Where(source => source.IsEnabled && source.Priority >= minPriority && source.Priority <= maxPriority)
            .Where(source => categoryPrefix is null || (source.Category ?? string.Empty).StartsWith(categoryPrefix, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var scraperMap = scrapers.ToDictionary(scraper => scraper.SourceName, StringComparer.OrdinalIgnoreCase);
        var touchedSources = new List<string>();
        var totalFound = 0;
        var totalEligible = 0;
        var totalNew = 0;

        foreach (var source in enabledSources)
        {
            if (!scraperMap.TryGetValue(source.Name, out var scraper))
            {
                continue;
            }

            logger.LogInformation("Scraping bandi source {SourceName}", source.Name);

            var scrapeResult = await scraper.ScrapeAsync(source, ct);
            var items = scrapeResult.Items.ToList();
            touchedSources.Add(source.Name);
            totalFound += items.Count;

            var sourceEligible = 0;
            var sourceNew = 0;

            foreach (var item in items)
            {
                var text = CleanText($"{item.Title} {item.BodyText}");
                if (userExclusions.Any(w => text.ToLowerInvariant().Contains(w)))
                {
                    continue;
                }

                var isArtistic = IsArtistic(text);
                if (isArtistic)
                {
                    totalEligible++;
                    sourceEligible++;
                }

                var issuerName = item.IssuerName ?? InferIssuerName(source.Name, item.Title, item.BodyText);
                var discipline = InferDiscipline(item.Title, item.BodyText);
                var role = InferRole(item.Title, item.BodyText);
                var confidenceScore = CalculateConfidence(text, source, role, discipline, item.Deadline);
                var status = InferStatus(item.Deadline, confidenceScore, role, discipline);

                var bando = Bando.Create(
                    title: CleanText(item.Title),
                    issuerName: issuerName,
                    issuerType: InferIssuerType(source),
                    sourceName: source.Name,
                    sourceUrl: item.SourceUrl,
                    bodyText: CleanText(item.BodyText),
                    isPublic: (source.Category ?? string.Empty).Contains("P1", StringComparison.OrdinalIgnoreCase),
                    confidenceScore: confidenceScore,
                    status: status,
                    applicationUrl: item.ApplicationUrl,
                    publishedAt: item.PublishedAt,
                    deadline: item.Deadline,
                    location: item.Location,
                    discipline: discipline,
                    role: role);

                if (await bandoRepository.ExistsByHashAsync(bando.ContentHash, ct))
                {
                    continue;
                }

                await bandoRepository.AddAsync(bando, ct);
                totalNew++;
                sourceNew++;
            }

            source.RecordRun(items.Count, sourceEligible, sourceNew, scrapeResult.Error);
            await sourceRepository.UpdateAsync(source, ct);
        }

        foreach (var source in enabledSources.Where(source => !scraperMap.ContainsKey(source.Name)))
        {
            logger.LogInformation("Scraping unregistered bando source {SourceName} (category: {Category})", source.Name, source.Category);

            string? curatedError = null;
            List<ScrapedBandoItem> items;
            try
            {
                // Teatro/fondazione sources (P2) use the generic teatro scraper which tries known paths.
                // Pure P3 curated sources use the simple link-regex fallback.
                if (genericScraper is not null && !(source.Category ?? string.Empty).Contains("P3", StringComparison.OrdinalIgnoreCase))
                {
                    items = (await genericScraper.ScrapeForSourceAsync(source, ct)).ToList();
                }
                else
                {
                    items = (await ScrapeCuratedSourceAsync(source, ct)).ToList();
                }
            }
            catch (HttpRequestException ex)
            {
                curatedError = ex.StatusCode.HasValue ? $"HTTP {(int)ex.StatusCode}" : "Endpoint non raggiungibile";
                logger.LogWarning("Unregistered source {Source} HTTP error: {Msg}", source.Name, curatedError);
                items = [];
            }
            catch (Exception ex)
            {
                curatedError = ex.Message.Length > 200 ? ex.Message[..200] : ex.Message;
                logger.LogError(ex, "Unregistered source {Source} error", source.Name);
                items = [];
            }

            touchedSources.Add(source.Name);
            totalFound += items.Count;

            var sourceEligibleC = 0;
            var sourceNewC = 0;

            foreach (var item in items)
            {
                var text = CleanText($"{item.Title} {item.BodyText}");
                if (userExclusions.Any(w => text.ToLowerInvariant().Contains(w)))
                {
                    continue;
                }

                var isArtistic = IsArtistic(text);
                if (isArtistic)
                {
                    totalEligible++;
                    sourceEligibleC++;
                }

                var issuerName = item.IssuerName ?? source.Name;
                var discipline = InferDiscipline(item.Title, item.BodyText);
                var role = InferRole(item.Title, item.BodyText);
                var confidenceScore = CalculateConfidence(text, source, role, discipline, item.Deadline);
                var status = InferStatus(item.Deadline, confidenceScore, role, discipline);

                var bando = Bando.Create(
                    title: CleanText(item.Title),
                    issuerName: issuerName,
                    issuerType: InferIssuerType(source),
                    sourceName: source.Name,
                    sourceUrl: item.SourceUrl,
                    bodyText: CleanText(item.BodyText),
                    isPublic: (source.Category ?? string.Empty).Contains("P1", StringComparison.OrdinalIgnoreCase),
                    confidenceScore: confidenceScore,
                    status: status,
                    applicationUrl: item.ApplicationUrl,
                    publishedAt: item.PublishedAt,
                    deadline: item.Deadline,
                    location: item.Location,
                    discipline: discipline,
                    role: role);

                if (await bandoRepository.ExistsByHashAsync(bando.ContentHash, ct))
                {
                    continue;
                }

                await bandoRepository.AddAsync(bando, ct);
                totalNew++;
                sourceNewC++;
            }

            source.RecordRun(items.Count, sourceEligibleC, sourceNewC, curatedError);
            await sourceRepository.UpdateAsync(source, ct);
        }

        return new BandoScrapeResult(totalFound, totalEligible, totalNew, touchedSources);
    }

    internal static bool IsArtistic(string text)
    {
        var normalized = text.ToLowerInvariant();
        if (HardExcludedKeywords.Any(keyword => normalized.Contains(keyword)))
        {
            return false;
        }

        var score = GetPositiveSignalScore(normalized) - GetPenaltyScore(normalized);
        return score >= 0.10m;
    }

    internal static string InferIssuerType(DataSource source)
    {
        if (source.Name.Contains("MiC", StringComparison.OrdinalIgnoreCase) ||
            source.Name.Contains("inPA", StringComparison.OrdinalIgnoreCase) ||
            source.Name.Contains("Gazzetta", StringComparison.OrdinalIgnoreCase))
        {
            return "PA";
        }

        if (source.Name.Contains("fondazioni", StringComparison.OrdinalIgnoreCase))
        {
            return "Fondazione lirico-sinfonica";
        }

        return "Teatro o organismo culturale";
    }

    internal static string InferIssuerName(string sourceName, string title, string bodyText)
    {
        if (sourceName.Contains("Gazzetta", StringComparison.OrdinalIgnoreCase))
        {
            var match = Regex.Match($"{title} {bodyText}", @"(?:presso|per il|per la|presso la)\s+([A-Z][^.:\n]{4,80})", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return CleanText(match.Groups[1].Value);
            }
        }

        return sourceName;
    }

    internal static string? InferDiscipline(string title, string bodyText)
    {
        var text = $"{title} {bodyText}".ToLowerInvariant();
        if (text.Contains("danza") || text.Contains("ballo")) return "Danza";
        if (text.Contains("orchestra") || text.Contains("music") || text.Contains("coro")) return "Musica";
        if (text.Contains("attore") || text.Contains("attrice") || text.Contains("teatro")) return "Teatro";
        return "Spettacolo";
    }

    internal static string? InferRole(string title, string bodyText)
    {
        var text = $"{title} {bodyText}".ToLowerInvariant();
        var role = HighSignalKeywords.Keys.Concat(MediumSignalKeywords.Keys)
            .FirstOrDefault(keyword => text.Contains(keyword));
        return role is null ? null : CleanText(role);
    }

    internal static decimal CalculateConfidence(
        string text,
        DataSource source,
        string? role,
        string? discipline,
        DateTime? deadline)
    {
        decimal score = source.IsOfficial ? 0.48m : 0.30m;
        var normalized = text.ToLowerInvariant();

        score += GetPositiveSignalScore(normalized);
        score -= GetPenaltyScore(normalized);

        if (normalized.Contains("concorso") || normalized.Contains("selezione"))
        {
            score += 0.10m;
        }

        if (role is not null)
        {
            score += 0.05m;
        }

        if (discipline is not null && !string.Equals(discipline, "Spettacolo", StringComparison.OrdinalIgnoreCase))
        {
            score += 0.04m;
        }

        if (deadline.HasValue)
        {
            score += 0.03m;
        }

        if (HardExcludedKeywords.Any(keyword => normalized.Contains(keyword)))
        {
            score -= 0.60m;
        }

        return Math.Clamp(score, 0.05m, 0.99m);
    }

    internal static string InferStatus(DateTime? deadline, decimal confidenceScore, string? role, string? discipline)
    {
        if (deadline.HasValue && deadline.Value.Date < DateTime.UtcNow.Date)
        {
            return "Scaduto";
        }

        if (confidenceScore < 0.78m ||
            role is null ||
            string.Equals(discipline, "Spettacolo", StringComparison.OrdinalIgnoreCase))
        {
            return "Da rivedere";
        }

        return "Pubblicato";
    }

    internal static string CleanText(string value) =>
        Regex.Replace(value, @"\s+", " ").Trim();

    private static decimal GetPositiveSignalScore(string text)
    {
        decimal score = 0m;

        foreach (var entry in HighSignalKeywords)
        {
            if (text.Contains(entry.Key))
            {
                score += entry.Value;
            }
        }

        foreach (var entry in MediumSignalKeywords)
        {
            if (text.Contains(entry.Key))
            {
                score += entry.Value;
            }
        }

        return score;
    }

    private static decimal GetPenaltyScore(string text)
    {
        decimal score = 0m;

        foreach (var entry in ReviewPenaltyKeywords)
        {
            if (text.Contains(entry.Key))
            {
                score += entry.Value;
            }
        }

        return score;
    }

    private static async Task<IEnumerable<ScrapedBandoItem>> ScrapeCuratedSourceAsync(DataSource source, CancellationToken ct)
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.Add("User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/124 Safari/537.36");

        var html = await http.GetStringAsync(source.BaseUrl, ct);
        var baseUri = new Uri(source.BaseUrl!);
        var candidates = new List<(string Title, string PageUrl)>();

        var linkMatches = Regex.Matches(
            html,
            @"<a\s[^>]*href=[""']([^""']+)[""'][^>]*>(.*?)</a>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);

        foreach (Match match in linkMatches.Cast<Match>().Take(120))
        {
            var rawLink = match.Groups[1].Value;
            if (rawLink.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) continue;

            var linkText = WebUtility.HtmlDecode(Regex.Replace(match.Groups[2].Value, "<.*?>", " "));
            var title = CleanText(linkText);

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
        foreach (var (title, pageUrl) in candidates.DistinctBy(c => c.PageUrl, StringComparer.OrdinalIgnoreCase).Take(20))
        {
            var bodyText = title;
            DateTime? deadline = null;
            string? pdfUrl = null;

            try
            {
                var detailHtml = await http.GetStringAsync(pageUrl, ct);

                // Extract text (simple regex strip — no AngleSharp in Application layer)
                bodyText = CleanText(Regex.Replace(detailHtml, "<.*?>", " "));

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

    // Minimal deadline extractor for Application layer (no regex imports needed — already using System.Text.RegularExpressions)
    private static DateTime? ExtractDeadlineFromText(string text)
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

    private static readonly string[] EnglishCuratedKeywords =
    [
        "open call", "call for", "audition", "casting",
        "submission", "apply by", "deadline",
        "residency", "grant", "funding", "mobility"
    ];

    private static bool LooksCuratedAndArtistic(string title)
    {
        var text = title.ToLowerInvariant();
        return (text.Contains("bando") || text.Contains("audizione") || text.Contains("selezione") || text.Contains("concorso")
                || EnglishCuratedKeywords.Any(keyword => text.Contains(keyword)))
            && GetPositiveSignalScore(text) > 0m
            && !HardExcludedKeywords.Any(keyword => text.Contains(keyword));
    }
}

public record BandoScrapeResult(
    int TotalFound,
    int TotalEligible,
    int TotalNew,
    IReadOnlyList<string> Sources);
