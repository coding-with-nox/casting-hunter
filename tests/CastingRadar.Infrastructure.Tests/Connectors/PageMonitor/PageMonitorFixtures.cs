using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;

namespace CastingRadar.Infrastructure.Tests.Connectors.PageMonitor;

/// <summary>Fixture HTML offline (due versioni della stessa pagina) e fetcher finto.</summary>
internal static class PageMonitorFixtures
{
    private const string Filler =
        "Il bando sostiene la produzione di spettacoli dal vivo di compagnie e artisti under 35 residenti in Toscana. " +
        "Le domande si presentano online secondo le modalita' indicate nella sezione dedicata e nell'avviso integrale.";

    /// <summary>Versione base: contatore visite e data odierna sono rumore da ignorare.</summary>
    public static string PageV1(string visits = "1234", string today = "9 dicembre 2026") => $$"""
        <html><head><title>Bando Spettacolo &amp; Teatro</title>
        <script>var x = {{visits}};</script><style>.a{color:red}</style></head>
        <body>
          <div id="cookie-banner">Questo sito usa i cookie</div>
          <header><span class="visits">Visite: {{visits}}</span> <span class="today">{{today}}</span></header>
          <main><h1>Bando spettacolo dal vivo</h1>
            <p>{{Filler}}</p>
            <ul><li>Scadenza: da definire</li><li>Contributo massimo: da verificare</li></ul>
          </main>
          <noscript>Abilita JavaScript</noscript>
        </body></html>
        """;

    /// <summary>Stesso contenuto, solo indentazione e a capo diversi.</summary>
    public static string PageV1Reformatted() => PageV1().Replace("><", ">\n\n   <").Replace("  ", "      ");

    /// <summary>Contenuto realmente cambiato: nuova scadenza.</summary>
    public static string PageV2() => PageV1().Replace("Scadenza: da definire", "Scadenza: 30 aprile");

    public const string JsShell = "<html><head><title>App</title></head><body><div id=\"root\"></div><script src=\"app.js\"></script></body></html>";

    public static DataSourceInfo Source(string url = "https://example.org/bandi", string? optionsJson = null) => new(
        1, "Monitor - test", DataSourceKind.PageMonitor, "page-monitor", url, SourceRegion.Italy, null, null, 200, true,
        optionsJson, null, null, RobotsPolicy.Respect, UserAgentPolicy.Honest, null);

    public static ConnectorContext Context(
        IPoliteFetcher http, string? state = null, string url = "https://example.org/bandi", string? optionsJson = null) =>
        new(Source(url, optionsJson), http, TimeProvider.System, null, state, RunTrigger.Manual, NullLogger.Instance);
}

internal sealed class FakeFetcher : IPoliteFetcher
{
    public FetchResponse Response { get; set; } = new(200, "", new Dictionary<string, string>());
    public List<FetchOptions?> Requests { get; } = [];

    public Task<FetchResponse> GetAsync(Uri url, FetchOptions? options = null, CancellationToken ct = default)
    {
        Requests.Add(options);
        return Task.FromResult(Response);
    }

    public Task<FetchResponse> SendAsync(HttpRequestMessage request, FetchOptions? options = null, CancellationToken ct = default) =>
        throw new NotSupportedException();
    public Task<Stream> OpenReadAsync(Uri url, FetchOptions? options = null, CancellationToken ct = default) =>
        throw new NotSupportedException();
    public Task<string> DownloadToTempFileAsync(Uri url, long maxBytes, CancellationToken ct = default) =>
        throw new NotSupportedException();
}

/// <summary>Esegue run successivi del connettore propagando il checkpoint come farebbe il runner.</summary>
internal sealed class PageMonitorConnectorHarness(string? optionsJson = null)
{
    public CastingRadar.Infrastructure.Connectors.PageMonitor.PageMonitorConnector Connector { get; } = new();
    public FakeFetcher Http { get; } = new();
    public string? State { get; private set; }

    public void Serve(string html, int status = 200, IReadOnlyDictionary<string, string>? headers = null) =>
        Http.Response = new FetchResponse(status, html, headers ?? new Dictionary<string, string>());

    public ConnectorContext Context() => PageMonitorFixtures.Context(Http, State, optionsJson: optionsJson);

    /// <summary>Un run completo: raccoglie gli item e aggiorna lo state come il runner.</summary>
    public async Task<List<ConnectorItem>> RunAsync(string? newOptionsJson = null)
    {
        var ctx = newOptionsJson is null ? Context() : PageMonitorFixtures.Context(Http, State, optionsJson: newOptionsJson);
        var items = new List<ConnectorItem>();
        await foreach (var i in Connector.FetchAsync(ctx, CancellationToken.None))
        {
            items.Add(i);
            if (i is ConnectorCheckpoint cp) State = cp.StateJson;
        }
        return items;
    }
}
