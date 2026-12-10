using CastingRadar.Application.Connectors;
using CastingRadar.Application.Scoring;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.Legacy;
using CastingRadar.Infrastructure.Scoring;
using CastingRadar.Infrastructure.Tests.Connectors.AnacPvl;

namespace CastingRadar.Infrastructure.Tests.Connectors.Legacy.Bando;

/// <summary>Test storici di ScrapeBandiPhaseOneHandlerCuratedTests, ripuntati a CuratedLinksBandoScraper (WP-L1).</summary>
public class CuratedLinksBandoScraperTests
{
    internal static CuratedLinksBandoScraper NewScraper() =>
        new(new BandoScorer(ScoringConfiguration.LoadEmbedded(), TimeProvider.System));

    [Theory]
    [InlineData("Deadline: 12 January 2027", 2027, 1, 12)]
    [InlineData("Apply by 12/25/2027", 2027, 12, 25)]
    [InlineData("Applications close on January 15, 2027", 2027, 1, 15)]
    public void ExtractDeadlineFromText_ParsesEnglishFormats(string text, int year, int month, int day)
    {
        var result = CuratedLinksBandoScraper.ExtractDeadlineFromText(text);
        Assert.NotNull(result);
        Assert.Equal(new DateTime(year, month, day), result!.Value.Date);
    }

    [Fact]
    public void ExtractDeadlineFromText_ReturnsNullForUnrelatedText()
    {
        Assert.Null(CuratedLinksBandoScraper.ExtractDeadlineFromText("Welcome to our website, cookie policy applies."));
    }

    [Fact]
    public void ExtractDeadlineFromText_ParsesItalianFormat()
    {
        var d = CuratedLinksBandoScraper.ExtractDeadlineFromText("Le domande vanno presentate entro il 15/03/2027.");
        Assert.Equal(new DateTime(2027, 3, 15), d!.Value.Date);
    }

    [Theory]
    [InlineData("Open Call for Actor 2027")]
    [InlineData("Casting audition for dancer")]
    [InlineData("Bando di selezione artistica per il teatro")]
    public void LooksCuratedAndArtistic_AcceptsRelevantTitles(string title) =>
        Assert.True(NewScraper().LooksCuratedAndArtistic(title));

    [Theory]
    [InlineData("Privacy Policy")]
    [InlineData("Contact us")]
    [InlineData("Gara d'appalto per fornitura software")]
    public void LooksCuratedAndArtistic_RejectsIrrelevantTitles(string title) =>
        Assert.False(NewScraper().LooksCuratedAndArtistic(title));

    [Fact]
    public async Task Scrape_KeepsOnlyLinksWithDeadlineOrPdf_AndUsesPoliteFetcher()
    {
        const string listing = """
            <a href="/bando-audizione-attori">Bando audizione attori 2027</a>
            <a href="/bando-solo-titolo">Bando selezione danzatore</a>
            <a href="mailto:x@y.it">Bando audizione</a>
            <a href="/privacy">Privacy</a>
            """;
        var fetcher = new FakeFetcher(u => u.AbsolutePath switch
        {
            "/curata" => FakeFetcher.Json(listing),
            "/bando-audizione-attori" => FakeFetcher.Json("Audizione attori. Scadenza: 20/05/2027. <a href=\"doc/bando.pdf\">PDF</a>"),
            "/bando-solo-titolo" => FakeFetcher.Json("Nessuna data."),
            _ => FakeFetcher.Status(404),
        });
        var info = Info("Associazione X", "https://curata.example.invalid/curata");

        var items = await NewScraper().ScrapeAsync(info, fetcher, CancellationToken.None);

        var item = Assert.Single(items);
        Assert.Equal("Bando audizione attori 2027", item.Title);
        Assert.Equal("https://curata.example.invalid/bando-audizione-attori", item.SourceUrl);
        Assert.Equal(new DateTime(2027, 5, 20), item.Deadline!.Value.Date);
        Assert.Equal("https://curata.example.invalid/doc/bando.pdf", item.ApplicationUrl);
        Assert.Equal("Associazione X", item.IssuerName);
    }

    [Fact]
    public async Task Scrape_ListingHttpError_IsConnectorExceptionWithLegacyText()
    {
        var ex = await Assert.ThrowsAsync<ConnectorException>(() =>
            NewScraper().ScrapeAsync(Info("X", "https://curata.example.invalid/"), new FakeFetcher(_ => FakeFetcher.Status(404)), CancellationToken.None));
        Assert.Equal("HTTP 404", ex.Message);
        Assert.Equal(ConnectorFailureKind.Http, ex.Kind);
    }

    internal static DataSourceInfo Info(string name, string url, string category = "P3 - Associazioni e organismi curati", string? options = null) =>
        new(1, name, DataSourceKind.Bando, "legacy-bando", url, SourceRegion.Italy, null, category, 20, false, options,
            null, null, RobotsPolicy.ReportOnly, UserAgentPolicy.Browser, null);
}
