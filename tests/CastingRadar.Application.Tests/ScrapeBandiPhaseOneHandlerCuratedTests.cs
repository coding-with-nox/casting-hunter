using System.Reflection;
using CastingRadar.Application.UseCases.ScrapeBandiPhaseOne;

namespace CastingRadar.Application.Tests;

public class ScrapeBandiPhaseOneHandlerCuratedTests
{
    private static readonly Type HandlerType = typeof(ScrapeBandiPhaseOneHandler);

    private static DateTime? ExtractDeadline(string text)
    {
        var method = HandlerType.GetMethod("ExtractDeadlineFromText", BindingFlags.NonPublic | BindingFlags.Static)!;
        return (DateTime?)method.Invoke(null, [text]);
    }

    private static bool LooksCuratedAndArtistic(string title)
    {
        var method = HandlerType.GetMethod("LooksCuratedAndArtistic", BindingFlags.NonPublic | BindingFlags.Static)!;
        return (bool)method.Invoke(null, [title])!;
    }

    [Theory]
    [InlineData("Deadline: 12 January 2027", 2027, 1, 12)]
    [InlineData("Apply by 12/25/2027", 2027, 12, 25)]
    [InlineData("Applications close on January 15, 2027", 2027, 1, 15)]
    public void ExtractDeadlineFromText_ParsesEnglishFormats(string text, int year, int month, int day)
    {
        var result = ExtractDeadline(text);
        Assert.NotNull(result);
        Assert.Equal(new DateTime(year, month, day), result!.Value.Date);
    }

    [Fact]
    public void ExtractDeadlineFromText_ReturnsNullForUnrelatedText()
    {
        Assert.Null(ExtractDeadline("Welcome to our website, cookie policy applies."));
    }

    [Theory]
    [InlineData("Open Call for Actor 2027")]
    [InlineData("Casting audition for dancer")]
    [InlineData("Bando di selezione artistica per il teatro")]
    public void LooksCuratedAndArtistic_AcceptsRelevantTitles(string title)
    {
        Assert.True(LooksCuratedAndArtistic(title));
    }

    [Theory]
    [InlineData("Privacy Policy")]
    [InlineData("Contact us")]
    [InlineData("Gara d'appalto per fornitura software")]
    public void LooksCuratedAndArtistic_RejectsIrrelevantTitles(string title)
    {
        Assert.False(LooksCuratedAndArtistic(title));
    }
}
