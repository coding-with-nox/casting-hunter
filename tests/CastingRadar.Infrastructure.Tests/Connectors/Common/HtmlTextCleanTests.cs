using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Tests.Connectors.Common;

public class HtmlTextCleanTests
{
    [Fact]
    public void Clean_RemovesMustacheAndTruncatedMarkup()
    {
        var raw = "{{#events}} <a href=\"{{ originalObject.url }}\" class=\"banner__link\"> <div class=\"banner-area\"> Audizioni aperte <img src=\"{{ ori";
        Assert.Equal("Audizioni aperte", HtmlText.Clean(raw));
    }

    [Theory]
    [InlineData("{% if x %}Ciao{% endif %} mondo", "Ciao mondo")]
    [InlineData("<p>Ciao <b>mondo</b></p>", "Ciao mondo")]
    [InlineData("&lt;p&gt;Ciao&lt;/p&gt; mondo", "Ciao mondo")]
    [InlineData("&amp;lt;div&amp;gt;Ciao&amp;lt;/div&amp;gt;", "Ciao")]
    [InlineData("Testo <!-- nota --> utile", "Testo utile")]
    [InlineData("A<script>var a=1;alert(a)</script>B<style>p{color:red;}</style>C", "A B C")]
    public void Clean_StripsMarkup(string raw, string expected) => Assert.Equal(expected, HtmlText.Clean(raw));

    [Fact]
    public void Clean_RemovesCssBlocks() =>
        Assert.Equal("Casting teatro", HtmlText.Clean(".banner-area { color: red; margin: 0 } Casting teatro"));

    [Fact]
    public void Clean_RemovesObviousJs() =>
        Assert.Equal("Casting", HtmlText.Clean("function init(a) { return a; } var x = 1; document.write(x); Casting"));

    [Fact]
    public void Clean_DecodesEntitiesAndCollapsesSpaces() =>
        Assert.Equal("Rock & Roll", HtmlText.Clean("Rock &amp;   Roll"));

    [Theory]
    [InlineData("Cerchiamo attori <3 amanti del teatro")]
    [InlineData("Eta' a < b e c > d")]
    [InlineData("Testo normale, con punteggiatura.")]
    [InlineData("Cachet: 100 euro\nsecondo riga")]
    public void Clean_LeavesPlainTextUntouched(string plain) => Assert.Equal(plain, HtmlText.Clean(plain));

    [Fact]
    public void Clean_IsIdempotent()
    {
        var once = HtmlText.Clean("<p>{{x}} Ciao &amp; <i>a</i></p>");
        Assert.Equal(once, HtmlText.Clean(once));
    }

    [Fact]
    public void Clean_NullOrEmpty() { Assert.Equal("", HtmlText.Clean(null)); Assert.Equal("", HtmlText.Clean("")); }

    [Fact]
    public void Clean_RemovesFlattenedMinifiedJs()
    {
        var raw = "Stagione 26/27 ict\";function e(){return(e=Object.assign||function(t){for(var r=1;r<arguments.length;r++){var n,a=arguments[r];for(n in a)Object.prototype.hasOwnProperty.call(a,n)&&(t[n]=a[n])}return t}).apply(this,arguments)} Contatti biglietteria";
        var c = HtmlText.Clean(raw);
        Assert.Equal("Stagione 26/27 Contatti biglietteria", c);
    }

    [Fact]
    public void Clean_RemovesCdataCommentsAndWpI18nJson()
    {
        var raw = "*/ /* */ /* */ /* <![CDATA[ */ ( )( \"default\", {\"translation-revision-date\":\"2026-12-02 22:30:02+0000\",\"generator\":\"GlotPress\\/4.1.0\",\"domain\":\"messages\",\"locale_data\":{\"messages\":{\"\":{\"domain\":\"messages\"}}}} ); /* ]]> */ Programma serata";
        var c = HtmlText.Clean(raw);
        Assert.DoesNotContain("{", c);
        Assert.DoesNotContain("translation", c);
        Assert.DoesNotContain("CDATA", c);
        Assert.EndsWith("Programma serata", c);
    }

    [Fact]
    public void Clean_RemovesEmptiedCssResidue() =>
        Assert.Equal("Scopri il teatro Cartellone 26/27", HtmlText.Clean("} - } } - } } - } } Scopri il teatro Cartellone 26/27"));

    [Fact]
    public void Clean_BinaryOrPdfBecomesEmpty()
    {
        Assert.Equal("", HtmlText.Clean("%PDF-1.7 4 0 obj << /BitsPerComponent 8 >> stream"));
        Assert.Equal("", HtmlText.Clean("\u0001\u0002\uFFFD\uFFFD\0\u0003ab\uFFFD\u0004\uFFFD"));
        Assert.Equal("Qualita accreditamento", HtmlText.Clean("Qualita\uFFFD accreditamento " + new string('a', 200).Replace("a", "x ")[..0]));
    }

    [Theory]
    [InlineData("Rock & Roll - Roma / Milano (2026)")]
    [InlineData("Scadenza 30 giugno; invio via email a info@teatro.it")]
    [InlineData("Vedi https://x.it/a?b=1&c=2&d=3 per info")]
    public void Clean_PlainTextWithPunctuationUnchanged(string plain) => Assert.Equal(plain, HtmlText.Clean(plain));
}
