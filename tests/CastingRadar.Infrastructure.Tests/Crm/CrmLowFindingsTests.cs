using CastingRadar.Application.Crm;
using CastingRadar.Application.DTOs;
using CastingRadar.Infrastructure.Persistence.Repositories;

namespace CastingRadar.Infrastructure.Tests.Crm;

public class CrmLowFindingsTests
{
    [Theory]
    [InlineData("https://example.org/x", "https://example.org/x")]
    [InlineData("http://example.org", "http://example.org")]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("ftp://example.org", null)]
    [InlineData("data:text/html,x", null)]
    [InlineData("/relativo", null)]
    [InlineData("www.example.org", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void LeadSink_HttpUrl_OnlyAbsoluteHttp(string? input, string? expected) =>
        Assert.Equal(expected, CrmLeadSink.HttpUrl(input));

    [Fact]
    public void Distribution_Validate_RejectsMoreThan50LossReasons()
    {
        DistributionSettingsRequest Req(int n) => new(
            new FollowUpSettingsDto(true, "0 8 * * 1", "Europe/Rome", 7, 14),
            Enumerable.Range(0, n).Select(i => $"Motivo {i}").ToList());
        Assert.Null(DistributionSettingsService.Validate(Req(50)));
        Assert.NotNull(DistributionSettingsService.Validate(Req(51)));
    }
}
