using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Infrastructure.Scrapers.Bandi;
using Microsoft.Extensions.Logging.Abstractions;

namespace CastingRadar.Infrastructure.Tests.Scrapers;

public class LoadDocumentStripTests
{
    private const string Html =
        "<html><head><style>.a{color:red}</style><meta charset=utf-8><link rel=stylesheet href=x.css></head>" +
        "<body><script>var x=1;</script><template><p>{{ t }}</p></template><svg><text>S</text></svg>" +
        "<img src=a.png alt=altro><picture><source srcset=b.png></picture><iframe src=z></iframe>" +
        "<div id=c>Testo <a href=\"/bando.pdf\">Scarica</a> fine</div><noscript>NS</noscript></body></html>";

    private sealed class Handler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(Html) });
    }

    private sealed class Factory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new Handler());
    }

    private sealed class TestScraper() : BaseBandoScraper(new Factory(), NullLogger.Instance)
    {
        public override string SourceName => "test";
        public Task<AngleSharp.Dom.IDocument> Load() => LoadDocumentAsync("http://localhost/", CancellationToken.None);
        protected override Task<IEnumerable<ScrapedBandoItem>> ScrapeInternalAsync(DataSource s, CancellationToken ct) =>
            Task.FromResult<IEnumerable<ScrapedBandoItem>>([]);
    }

    [Fact]
    public async Task LoadDocumentAsync_RemovesNonContentNodesButKeepsLinks()
    {
        var doc = await new TestScraper().Load();
        Assert.Empty(doc.QuerySelectorAll("script,style,noscript,template,svg,img,picture,video,audio,iframe,object,embed,canvas,link,meta"));
        var text = doc.Body!.TextContent;
        Assert.DoesNotContain("var x", text);
        Assert.DoesNotContain("{{", text);
        Assert.DoesNotContain("NS", text);
        Assert.Equal("/bando.pdf", doc.QuerySelector("#c a")!.GetAttribute("href"));
    }
}
