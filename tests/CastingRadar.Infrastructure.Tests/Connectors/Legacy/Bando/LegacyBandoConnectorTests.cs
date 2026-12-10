using System.Net;
using System.Text;
using CastingRadar.Application.Connectors;
using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.Legacy;
using CastingRadar.Infrastructure.Scrapers.Bandi;
using CastingRadar.Infrastructure.Tests.Connectors.AnacPvl;
using CastingRadar.Infrastructure.Tests.Connectors.Foundation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace CastingRadar.Infrastructure.Tests.Connectors.Legacy.Bando;

public class LegacyBandoConnectorTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(respond(request));
    }

    private sealed class StubFactory(Func<HttpRequestMessage, HttpResponseMessage> respond) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new StubHandler(respond));
    }

    private static HttpResponseMessage Text(string body, string mediaType = "text/html") =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, mediaType) };

    private static LegacyBandoConnector NewConnector(
        IEnumerable<IBandoScraperStrategy>? scrapers = null, IGenericTeatroBandoScraper? generic = null) =>
        new(scrapers ?? [], generic ?? Mock.Of<IGenericTeatroBandoScraper>(), CuratedLinksBandoScraperTests.NewScraper());

    private static ConnectorContext Ctx(DataSourceInfo info, IPoliteFetcher? http = null) =>
        new(info, http ?? new FakeFetcher(_ => FakeFetcher.Status(404)), TimeProvider.System, null, null,
            RunTrigger.Schedule, NullLogger.Instance);

    private static async Task<List<ConnectorItem>> Drain(LegacyBandoConnector c, ConnectorContext ctx)
    {
        var list = new List<ConnectorItem>();
        await foreach (var i in c.FetchAsync(ctx, CancellationToken.None)) list.Add(i);
        return list;
    }

    [Fact]
    public void Connector_IsRegisteredForLegacyBandoType()
    {
        using var provider = TestServices.Build();
        var registry = provider.GetRequiredService<ConnectorRegistry>();
        var connector = registry.Get(LegacyConnectorTypes.Bando);
        Assert.IsType<LegacyBandoConnector>(connector);
        Assert.Equal(DataSourceKind.Bando, connector.Kind);
        Assert.Equal(ConnectorOutputs.Bando, connector.Outputs);
    }

    [Theory]
    [InlineData("P1 - Fonti nazionali", 1440)]
    [InlineData("P2 - Teatri e fondazioni", 10080)]
    [InlineData("P3 - Associazioni e organismi curati", 10080)]
    public void LegacyBandoSources_AreScheduledWithQ4Frequencies(string category, int minutes)
    {
        var s = DataSource.CreateBando("Fonte", category, "https://x.example.invalid/", 1);
        Assert.Equal(LegacyConnectorTypes.Bando, s.ConnectorType);
        Assert.Equal(ScheduleMode.Interval, s.ScheduleMode);
        Assert.Equal(minutes, s.IntervalMinutes);
    }

    [Fact]
    public async Task RegisteredScraper_ItemsAreMappedOneToOne()
    {
        var deadline = new DateTime(2027, 4, 1);
        var item = new ScrapedBandoItem("Audizione attori", "https://t.example.invalid/a", "Corpo", "https://t.example.invalid/a.pdf",
            new DateTime(2026, 12, 1), deadline, "Roma", "Teatro Alfa");
        var scraper = new Mock<IBandoScraperStrategy>();
        scraper.SetupGet(s => s.SourceName).Returns("teatro alfa");
        scraper.Setup(s => s.ScrapeAsync(It.IsAny<DataSource>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BandoScrapeSourceResult.Ok([item]));
        var info = CuratedLinksBandoScraperTests.Info("Teatro Alfa", "https://t.example.invalid/", "P2 - Teatri");

        var items = await Drain(NewConnector([scraper.Object]), Ctx(info));

        var c = Assert.IsType<BandoCandidate>(Assert.Single(items));
        Assert.Equal(("Audizione attori", "https://t.example.invalid/a", "Corpo"), (c.Title, c.SourceUrl, c.BodyText));
        Assert.Equal("https://t.example.invalid/a.pdf", c.ApplicationUrl);
        Assert.Equal(item.PublishedAt, c.PublishedAt);
        Assert.Equal(deadline, c.Deadline);
        Assert.Equal("Roma", c.Location);
        Assert.Equal("Teatro Alfa", c.IssuerName);
        Assert.Null(c.ExternalId);
    }

    [Theory]
    [InlineData("HTTP 503", ConnectorFailureKind.Http)]
    [InlineData("Endpoint non raggiungibile", ConnectorFailureKind.Http)]
    [InlineData("Timeout", ConnectorFailureKind.Timeout)]
    [InlineData("boom", ConnectorFailureKind.Parse)]
    public async Task RegisteredScraper_ErrorKeepsLegacyText(string error, ConnectorFailureKind kind)
    {
        var scraper = new Mock<IBandoScraperStrategy>();
        scraper.SetupGet(s => s.SourceName).Returns("Teatro Alfa");
        scraper.Setup(s => s.ScrapeAsync(It.IsAny<DataSource>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BandoScrapeSourceResult.Fail(error));
        var info = CuratedLinksBandoScraperTests.Info("Teatro Alfa", "https://t.example.invalid/", "P2 - Teatri");

        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Drain(NewConnector([scraper.Object]), Ctx(info)));
        Assert.Equal(error, ex.Message);
        Assert.Equal(kind, ex.Kind);
    }

    [Fact]
    public async Task UnregisteredP2Source_UsesGenericScraper_AndDefaultsIssuerToSourceName()
    {
        var generic = new Mock<IGenericTeatroBandoScraper>();
        generic.Setup(g => g.ScrapeForSourceAsync(It.IsAny<DataSource>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new ScrapedBandoItem("Bando danzatori", "https://t.example.invalid/b", "Bando danzatori")]);
        var info = CuratedLinksBandoScraperTests.Info("Teatro Beta", "https://t.example.invalid/", "P2 - Teatri");

        var items = await Drain(NewConnector(generic: generic.Object), Ctx(info));

        var c = Assert.IsType<BandoCandidate>(Assert.Single(items));
        Assert.Equal("Teatro Beta", c.IssuerName);
        generic.Verify(g => g.ScrapeForSourceAsync(It.Is<DataSource>(d => d.Name == "Teatro Beta" && d.BaseUrl == info.BaseUrl), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UnregisteredP3Source_UsesCuratedScraperWithContextFetcher()
    {
        var fetcher = new FakeFetcher(u => u.AbsolutePath switch
        {
            "/" => FakeFetcher.Json("<a href=\"/b1\">Bando audizione attori</a>"),
            "/b1" => FakeFetcher.Json("Scadenza: 01/06/2027"),
            _ => FakeFetcher.Status(404),
        });
        var generic = new Mock<IGenericTeatroBandoScraper>(MockBehavior.Strict);
        var info = CuratedLinksBandoScraperTests.Info("Associazione Z", "https://z.example.invalid/");

        var items = await Drain(NewConnector(generic: generic.Object), Ctx(info, fetcher));

        var c = Assert.IsType<BandoCandidate>(Assert.Single(items));
        Assert.Equal(new DateTime(2027, 6, 1), c.Deadline!.Value.Date);
        Assert.Equal(2, fetcher.Requests.Count);
    }

    [Fact]
    public async Task UnregisteredSource_HttpFailure_KeepsLegacyText()
    {
        var generic = new Mock<IGenericTeatroBandoScraper>();
        generic.Setup(g => g.ScrapeForSourceAsync(It.IsAny<DataSource>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("x", null, HttpStatusCode.NotFound));
        var info = CuratedLinksBandoScraperTests.Info("Teatro Beta", "https://t.example.invalid/", "P2 - Teatri");

        var ex = await Assert.ThrowsAsync<ConnectorException>(() => Drain(NewConnector(generic: generic.Object), Ctx(info)));
        Assert.Equal("HTTP 404", ex.Message);

        generic.Setup(g => g.ScrapeForSourceAsync(It.IsAny<DataSource>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("down"));
        ex = await Assert.ThrowsAsync<ConnectorException>(() => Drain(NewConnector(generic: generic.Object), Ctx(info)));
        Assert.Equal("Endpoint non raggiungibile", ex.Message);
    }

    // ---- inPA: stessi item dello scraper, da fixture ----

    private const string InpaPage = "<html><script>var apiurl = \"https://api.inpa.example.invalid\";</script></html>";

    private const string InpaApi = """
        {"content":[
          {"titolo":"Concorso per artisti del coro","url":"/concorsi/101","enteRiferimentoName":"Fondazione Lirica X","dataScadenza":"2027-03-15T00:00:00","dataPubblicazione":"2026-12-01T00:00:00"},
          {"titolo":"Concorso per attori di teatro","url":"https://www.inpa.gov.it/concorsi/102","dataScadenza":"2027-04-20T00:00:00"}
        ]}
        """;

    [Fact]
    public async Task Inpa_ProducesSameItemsFromFixture()
    {
        var factory = new StubFactory(req => req.Method == HttpMethod.Post ? Text(InpaApi, "application/json") : Text(InpaPage));
        var inpa = new InpaBandoScraper(factory, NullLogger<InpaBandoScraper>.Instance);
        var source = DataSource.CreateBando(inpa.SourceName, "P1 - Fonti nazionali", "https://www.inpa.gov.it/bandi-e-avvisi/", 1);

        var direct = await inpa.ScrapeAsync(source);
        Assert.Null(direct.Error);
        Assert.Equal(2, direct.Items.Count);

        var info = DataSourceInfo.FromEntity(source);
        var items = (await Drain(NewConnector([inpa]), Ctx(info))).Cast<BandoCandidate>().ToList();

        Assert.Equal(direct.Items.Count, items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            var d = direct.Items[i];
            Assert.Equal((d.Title, d.SourceUrl, d.BodyText, d.ApplicationUrl, d.PublishedAt, d.Deadline, d.Location, d.IssuerName),
                (items[i].Title, items[i].SourceUrl, items[i].BodyText, items[i].ApplicationUrl, items[i].PublishedAt, items[i].Deadline, items[i].Location, items[i].IssuerName));
        }
        Assert.Equal("https://www.inpa.gov.it/concorsi/101", items[0].SourceUrl);
        Assert.Equal("Fondazione Lirica X", items[0].IssuerName);
        Assert.Equal(new DateTime(2027, 3, 15), items[0].Deadline);
        Assert.Equal("inPA", items[1].IssuerName);
    }
}
