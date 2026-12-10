using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.PageMonitor;

namespace CastingRadar.Infrastructure.Tests.Connectors.PageMonitor;

public class PageMonitorConnectorTests
{
    private static PageChange? Change(List<ConnectorItem> items) => items.OfType<PageChange>().SingleOrDefault();

    [Fact]
    public async Task FirstRun_IsBaseline_AndWritesCheckpoint()
    {
        var h = new PageMonitorConnectorHarness();
        h.Serve(PageMonitorFixtures.PageV1());

        var items = await h.RunAsync();

        var change = Assert.Single(items.OfType<PageChange>());
        Assert.True(change.IsBaseline);
        Assert.Null(change.PreviousHash);
        Assert.Equal("Bando Spettacolo & Teatro", change.Title);
        Assert.Equal("https://example.org/bandi", change.Url);
        Assert.Single(items.OfType<ConnectorCheckpoint>());
        Assert.NotNull(h.State);
    }

    [Fact]
    public async Task SecondRun_SameContent_EmitsNoPageChange()
    {
        var h = new PageMonitorConnectorHarness();
        h.Serve(PageMonitorFixtures.PageV1());
        await h.RunAsync();

        var items = await h.RunAsync();

        Assert.Null(Change(items));
    }

    [Fact]
    public async Task ReformattedHtml_IsNotAChange()
    {
        var h = new PageMonitorConnectorHarness();
        h.Serve(PageMonitorFixtures.PageV1());
        await h.RunAsync();
        h.Serve(PageMonitorFixtures.PageV1Reformatted());

        Assert.Null(Change(await h.RunAsync()));
    }

    [Fact]
    public async Task ChangedContent_EmitsPageChangeWithPreviousHash()
    {
        var h = new PageMonitorConnectorHarness();
        h.Serve(PageMonitorFixtures.PageV1());
        var baseline = Change(await h.RunAsync())!;
        h.Serve(PageMonitorFixtures.PageV2());

        var change = Change(await h.RunAsync());

        Assert.NotNull(change);
        Assert.False(change.IsBaseline);
        Assert.Equal(baseline.NewHash, change.PreviousHash);
        Assert.NotEqual(baseline.NewHash, change.NewHash);

        // e il checkpoint e' aggiornato: un terzo run identico non segnala nulla
        Assert.Null(Change(await h.RunAsync()));
    }

    [Fact]
    public async Task NoiseChanges_WithIgnoreSelectors_AreNotAChange()
    {
        const string options = """{"ignoreSelectors":[".visits",".today"]}""";
        var h = new PageMonitorConnectorHarness(options);
        h.Serve(PageMonitorFixtures.PageV1("1234", "9 dicembre 2026"));
        await h.RunAsync();
        h.Serve(PageMonitorFixtures.PageV1("1301", "10 dicembre 2026"));

        Assert.Null(Change(await h.RunAsync()));
    }

    [Fact]
    public async Task NoiseChanges_WithoutIgnoreSelectors_AreAChange()
    {
        var h = new PageMonitorConnectorHarness();
        h.Serve(PageMonitorFixtures.PageV1("1234"));
        await h.RunAsync();
        h.Serve(PageMonitorFixtures.PageV1("1301"));

        Assert.NotNull(Change(await h.RunAsync()));
    }

    [Fact]
    public async Task ChangingSelectorOptions_RestartsFromBaseline()
    {
        var h = new PageMonitorConnectorHarness();
        h.Serve(PageMonitorFixtures.PageV1());
        await h.RunAsync();

        var items = await h.RunAsync("""{"selector":"main"}""");

        Assert.True(Change(items)!.IsBaseline);
    }

    [Fact]
    public async Task EmptyShell_FailsWithParse()
    {
        var h = new PageMonitorConnectorHarness();
        h.Serve(PageMonitorFixtures.JsShell);

        var ex = await Assert.ThrowsAsync<ConnectorException>(() => h.RunAsync());

        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
        Assert.Contains("JavaScript", ex.Message);
    }

    [Fact]
    public async Task EmptyBody_FailsWithParse()
    {
        var h = new PageMonitorConnectorHarness();
        h.Serve("");

        var ex = await Assert.ThrowsAsync<ConnectorException>(() => h.RunAsync());
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Theory]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(429)]
    [InlineData(503)]
    public async Task HttpErrors_AreHttpFailures(int status)
    {
        var h = new PageMonitorConnectorHarness();
        h.Serve("", status);

        var ex = await Assert.ThrowsAsync<ConnectorException>(() => h.RunAsync());

        Assert.Equal(ConnectorFailureKind.Http, ex.Kind);
        Assert.Equal($"HTTP {status}", ex.Message);
    }

    [Fact]
    public async Task NotModified_EmitsNothing_AndSecondRequestIsConditional()
    {
        var h = new PageMonitorConnectorHarness();
        h.Serve(PageMonitorFixtures.PageV1(), headers: new Dictionary<string, string>
        {
            ["ETag"] = "\"abc\"", ["Last-Modified"] = "Tue, 08 Dec 2026 10:00:00 GMT",
        });
        await h.RunAsync();
        h.Serve("", 304);

        var items = await h.RunAsync();

        Assert.Empty(items);
        Assert.Null(h.Http.Requests[0]);
        Assert.Equal("\"abc\"", h.Http.Requests[1]!.IfNoneMatch);
        Assert.Equal("Tue, 08 Dec 2026 10:00:00 GMT", h.Http.Requests[1]!.IfModifiedSince);
    }

    [Fact]
    public async Task CorruptedState_IsTreatedAsBaseline()
    {
        var h = new PageMonitorConnectorHarness();
        h.Serve(PageMonitorFixtures.PageV1());
        var ctx = PageMonitorFixtures.Context(h.Http, state: "{non json");

        var items = new List<ConnectorItem>();
        await foreach (var i in h.Connector.FetchAsync(ctx, CancellationToken.None)) items.Add(i);

        Assert.True(Change(items)!.IsBaseline);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ftp://example.org/x")]
    [InlineData("not a url")]
    public async Task MissingOrInvalidBaseUrl_IsConfigError(string? url)
    {
        var h = new PageMonitorConnectorHarness();
        var ctx = PageMonitorFixtures.Context(h.Http, url: url!);

        var ex = await Assert.ThrowsAsync<ConnectorException>(async () =>
        {
            await foreach (var _ in h.Connector.FetchAsync(ctx, CancellationToken.None)) { }
        });
        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
    }

    [Fact]
    public void ValidateOptions_AcceptsDefaults_AndRejectsBadOptions()
    {
        var c = new PageMonitorConnector();
        c.ValidateOptions(null);
        c.ValidateOptions("""{"selector":"main","ignoreSelectors":[".a","#b"],"minTextLength":50}""");

        Assert.Equal(ConnectorFailureKind.Config, Assert.Throws<ConnectorException>(() => c.ValidateOptions("""{"selectr":"x"}""")).Kind);
        Assert.Equal(ConnectorFailureKind.Config, Assert.Throws<ConnectorException>(() => c.ValidateOptions("""{"selector":"div["}""")).Kind);
        Assert.Equal(ConnectorFailureKind.Config, Assert.Throws<ConnectorException>(() => c.ValidateOptions("""{"minTextLength":-1}""")).Kind);
        Assert.Equal(ConnectorFailureKind.Config, Assert.Throws<ConnectorException>(() => c.ValidateOptions("""{"ignoreSelectors":[""]}""")).Kind);
    }

    [Fact]
    public void Connector_Metadata()
    {
        var c = new PageMonitorConnector();
        Assert.Equal("page-monitor", c.ConnectorType);
        Assert.Equal(DataSourceKind.PageMonitor, c.Kind);
        Assert.Equal(ConnectorOutputs.PageChange, c.Outputs);
    }
}

public class PageHashNormalizerTests
{
    [Fact]
    public void Selector_LimitsTheHashedRegion()
    {
        var a = PageHashNormalizer.Normalize(PageMonitorFixtures.PageV1("1", "lunedi"), new PageMonitorOptions { Selector = "main" });
        var b = PageHashNormalizer.Normalize(PageMonitorFixtures.PageV1("999", "martedi"), new PageMonitorOptions { Selector = "main" });
        Assert.Equal(a.Hash, b.Hash);
        Assert.DoesNotContain("Visite", a.Text);
    }

    [Fact]
    public void MissingSelector_IsParseError()
    {
        var ex = Assert.Throws<ConnectorException>(() =>
            PageHashNormalizer.Normalize(PageMonitorFixtures.PageV1(), new PageMonitorOptions { Selector = "#non-esiste" }));
        Assert.Equal(ConnectorFailureKind.Parse, ex.Kind);
    }

    [Fact]
    public void ScriptStyleNoscriptAndCookieBanner_AreRemoved()
    {
        var text = PageHashNormalizer.Normalize(PageMonitorFixtures.PageV1(), new PageMonitorOptions()).Text;
        Assert.DoesNotContain("var x", text);
        Assert.DoesNotContain("color:red", text);
        Assert.DoesNotContain("Abilita JavaScript", text);
        Assert.DoesNotContain("cookie", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Bando spettacolo dal vivo", text);
    }

    [Fact]
    public void AdjacentBlocks_AreSeparatedByASpace()
    {
        var a = PageHashNormalizer.Normalize("<body><p>uno</p><p>due</p></body>", new PageMonitorOptions());
        var b = PageHashNormalizer.Normalize("<body><p>uno</p>\n  <p>due</p></body>", new PageMonitorOptions());
        Assert.Equal("uno due", a.Text);
        Assert.Equal(a.Hash, b.Hash);
    }
}
