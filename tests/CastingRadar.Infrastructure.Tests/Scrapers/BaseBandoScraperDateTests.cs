using System.Reflection;
using CastingRadar.Infrastructure.Scrapers.Bandi;

namespace CastingRadar.Infrastructure.Tests.Scrapers;

public class BaseBandoScraperDateTests
{
    private static DateTime? Invoke(string text)
    {
        var method = typeof(BaseBandoScraper).GetMethod(
            "ExtractEnglishDateFromText", BindingFlags.NonPublic | BindingFlags.Static)!;
        return (DateTime?)method.Invoke(null, [text]);
    }

    [Theory]
    [InlineData("Deadline: 12 January 2027", 2027, 1, 12)]
    [InlineData("Apply by 12/25/2027", 2027, 12, 25)]
    [InlineData("Applications close on January 15, 2027", 2027, 1, 15)]
    public void ExtractEnglishDateFromText_ParsesValidFormats(string text, int year, int month, int day)
    {
        var result = Invoke(text);
        Assert.NotNull(result);
        Assert.Equal(new DateTime(year, month, day), result!.Value.Date);
    }

    [Theory]
    [InlineData("No date mentioned here")]
    [InlineData("")]
    public void ExtractEnglishDateFromText_ReturnsNullForInvalidInput(string text)
    {
        Assert.Null(Invoke(text));
    }
}
