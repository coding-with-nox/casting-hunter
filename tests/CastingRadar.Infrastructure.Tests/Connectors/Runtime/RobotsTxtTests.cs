using CastingRadar.Infrastructure.Connectors.Runtime;

namespace CastingRadar.Infrastructure.Tests.Connectors.Runtime;

public class RobotsTxtTests
{
    private const string Agent = PoliteFetcher.RobotsAgentToken;

    [Fact]
    public void AllowAll_AndDisallowAll_Singletons()
    {
        Assert.True(RobotsTxt.AllowAll.IsAllowed("/qualsiasi", Agent));
        Assert.False(RobotsTxt.DisallowAll.IsAllowed("/", Agent));
        Assert.False(RobotsTxt.DisallowAll.IsAllowed("/x/y", Agent));
    }

    [Fact]
    public void EmptyFile_AllowsEverything()
    {
        var r = RobotsTxt.Parse("");
        Assert.True(r.IsAllowed("/a", Agent));
        Assert.Null(r.CrawlDelaySeconds(Agent));
    }

    [Fact]
    public void Disallow_Prefix_BlocksOnlyMatchingPaths()
    {
        var r = RobotsTxt.Parse("User-agent: *\nDisallow: /private\n");
        Assert.False(r.IsAllowed("/private", Agent));
        Assert.False(r.IsAllowed("/private/page?x=1", Agent));
        Assert.True(r.IsAllowed("/public", Agent));
    }

    [Fact]
    public void EmptyDisallow_MeansNoRestriction()
    {
        var r = RobotsTxt.Parse("User-agent: *\nDisallow:\n");
        Assert.True(r.IsAllowed("/anything", Agent));
    }

    [Fact]
    public void LongestRuleWins_AllowOverridesShorterDisallow()
    {
        var r = RobotsTxt.Parse("User-agent: *\nDisallow: /docs\nAllow: /docs/open\n");
        Assert.False(r.IsAllowed("/docs/secret", Agent));
        Assert.True(r.IsAllowed("/docs/open/page", Agent));
    }

    [Fact]
    public void TiedLength_AllowWins()
    {
        var r = RobotsTxt.Parse("User-agent: *\nDisallow: /same\nAllow: /same\n");
        Assert.True(r.IsAllowed("/same", Agent));
    }

    [Fact]
    public void Wildcard_And_EndAnchor()
    {
        var r = RobotsTxt.Parse("User-agent: *\nDisallow: /*.pdf$\nDisallow: /tmp*/cache\n");
        Assert.False(r.IsAllowed("/files/a.pdf", Agent));
        Assert.True(r.IsAllowed("/files/a.pdf?download=1", Agent)); // '$' ancora la fine
        Assert.True(r.IsAllowed("/files/a.html", Agent));
        Assert.False(r.IsAllowed("/tmp123/cache", Agent));
    }

    [Fact]
    public void SpecificAgentGroup_TakesPrecedenceOverStar()
    {
        var r = RobotsTxt.Parse("User-agent: *\nDisallow: /\n\nUser-agent: CastingRadar\nDisallow: /admin\n");
        Assert.True(r.IsAllowed("/bandi", Agent));
        Assert.False(r.IsAllowed("/admin/x", Agent));
        Assert.False(r.IsAllowed("/bandi", "AltroBot"));
    }

    [Fact]
    public void AgentMatching_IsCaseInsensitive()
    {
        var r = RobotsTxt.Parse("USER-AGENT: castingradar\nDISALLOW: /x\n");
        Assert.False(r.IsAllowed("/x", "CastingRadar"));
    }

    [Fact]
    public void ConsecutiveUserAgentLines_ShareTheSameGroup()
    {
        var r = RobotsTxt.Parse("User-agent: foobot\nUser-agent: CastingRadar\nDisallow: /shared\n");
        Assert.False(r.IsAllowed("/shared", Agent));
    }

    [Fact]
    public void CrawlDelay_IsReadPerGroup()
    {
        var r = RobotsTxt.Parse("User-agent: *\nCrawl-delay: 10\n\nUser-agent: CastingRadar\nCrawl-delay: 2.5\n");
        Assert.Equal(2.5, r.CrawlDelaySeconds(Agent));
        Assert.Equal(10, r.CrawlDelaySeconds("Other"));
    }

    [Theory]
    [InlineData("User-agent: *\nCrawl-delay: abc\n")]
    [InlineData("User-agent: *\nCrawl-delay: -3\n")]
    [InlineData("User-agent: *\nDisallow: /x\n")]
    public void CrawlDelay_InvalidOrMissing_IsNull(string content) =>
        Assert.Null(RobotsTxt.Parse(content).CrawlDelaySeconds(Agent));

    [Fact]
    public void Comments_Bom_AndCrLf_AreHandled()
    {
        var r = RobotsTxt.Parse("﻿User-agent: * # tutti\r\nDisallow: /no # commento\r\n# solo commento\r\n");
        Assert.False(r.IsAllowed("/no", Agent));
        Assert.True(r.IsAllowed("/si", Agent));
    }

    [Fact]
    public void HtmlBody_ProducesNoDirectives()
    {
        var html = "<!DOCTYPE html>\n<html><head><title>Pagina non trovata</title></head>\n<body><h1>404</h1>\n<a href=\"http://x.org\">home</a></body></html>";
        var r = RobotsTxt.Parse(html);
        Assert.True(r.IsAllowed("/qualsiasi", Agent));
        Assert.Null(r.CrawlDelaySeconds(Agent));
    }

    [Fact]
    public void RulesBeforeAnyUserAgent_AreIgnored()
    {
        var r = RobotsTxt.Parse("Disallow: /x\nUser-agent: *\nDisallow: /y\n");
        Assert.True(r.IsAllowed("/x", Agent));
        Assert.False(r.IsAllowed("/y", Agent));
    }

    [Fact]
    public void EmptyPath_IsTreatedAsRoot()
    {
        var r = RobotsTxt.Parse("User-agent: *\nDisallow: /\n");
        Assert.False(r.IsAllowed("", Agent));
    }

    [Fact]
    public void Oversized_Content_IsTruncatedWithoutFailing()
    {
        var big = "User-agent: *\nDisallow: /a\n" + new string('#', RobotsTxt.MaxBytes + 1000) + "\nDisallow: /late\n";
        var r = RobotsTxt.Parse(big);
        Assert.False(r.IsAllowed("/a", Agent));
        Assert.True(r.IsAllowed("/late", Agent)); // oltre il limite di 500 KB: ignorato
    }
}
