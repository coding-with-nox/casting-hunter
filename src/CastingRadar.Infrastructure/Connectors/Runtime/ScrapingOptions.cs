using System.Reflection;

namespace CastingRadar.Infrastructure.Connectors.Runtime;

/// <summary>Sezione di configurazione "Scraping" (regole di rispetto del PoliteFetcher).</summary>
public sealed class ScrapingOptions
{
    public const string SectionName = "Scraping";
    public const string HonestUserAgentContact = "+https://github.com/coding-with-nox/casting-hunter";

    /// <summary>User-Agent onesto. Default: CastingRadar/&lt;versione&gt; (+repo). Nessun dato personale.</summary>
    public string UserAgent { get; set; } = DefaultHonestUserAgent();
    /// <summary>UA browser fisso (non a rotazione) per le fonti con policy Browser (eccezione documentata).</summary>
    public string BrowserUserAgent { get; set; } =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36";
    public int MinDelayPerHostMs { get; set; } = 2000;
    public int CrawlDelayCapSeconds { get; set; } = 30;
    public int RobotsCacheHours { get; set; } = 24;
    public int MaxRedirects { get; set; } = 5;
    public int RequestTimeoutSeconds { get; set; } = 30;
    public int MaxRetries { get; set; } = 2;
    /// <summary>Retry-After oltre questo tetto non viene atteso: la risposta 429/503 e' restituita al connettore.</summary>
    public int MaxRetryAfterSeconds { get; set; } = 60;
    public long MaxResponseBytes { get; set; } = 20 * 1024 * 1024;
    /// <summary>Cartella per i download temporanei (zip ANAC). null = temp di sistema.</summary>
    public string? TempDirectory { get; set; }
    /// <summary>Host ammessi anche se risolvono su indirizzi privati/loopback (default: nessuno).</summary>
    public string[] AllowedPrivateHosts { get; set; } = [];

    public static string DefaultHonestUserAgent()
    {
        var v = typeof(ScrapingOptions).Assembly.GetName().Version;
        var version = v is null ? "1.0.0" : $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";
        return $"CastingRadar/{version} ({HonestUserAgentContact})";
    }
}
