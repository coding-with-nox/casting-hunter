using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.Common;
using CastingRadar.Infrastructure.Tests.Connectors.TestKit;

namespace CastingRadar.Infrastructure.Tests.Connectors.Common;

public class ConnectorOptionsTests
{
    private sealed class PvlOptions : ConnectorOptions
    {
        public string? NutsPrefix { get; set; }
        public int OverlapDays { get; set; } = 3;
    }

    [Fact]
    public void Parse_null_gives_defaults()
    {
        var o = ConnectorOptions.Parse<PvlOptions>(null);
        Assert.False(o.EmitLeads);
        Assert.False(o.AllowNaturalPersons);
        Assert.Equal(3, o.OverlapDays);
    }

    [Fact]
    public void Parse_reads_common_and_specific_fields()
    {
        var o = ConnectorOptions.Parse<PvlOptions>(
            """{"defaultDestinatario":"Ente","emitLeads":true,"scoringProfile":"gare","maxPages":4,"allowNaturalPersons":true,"nutsPrefix":"ITI1"}""");
        Assert.Equal(Destinatario.Ente, o.DefaultDestinatario);
        Assert.True(o.EmitLeads);
        Assert.Equal("gare", o.ScoringProfile);
        Assert.Equal(4, o.MaxPages);
        Assert.True(o.AllowNaturalPersons);
        Assert.Equal("ITI1", o.NutsPrefix);
    }

    [Fact]
    public void Parse_unknown_member_goes_to_Config()
    {
        var ex = Assert.Throws<ConnectorException>(() => ConnectorOptions.Parse<PvlOptions>("""{"nutsPrefx":"IT"}"""));
        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
    }

    [Fact]
    public void Context_GetOptions_uses_the_same_strict_parser()
    {
        var seed = new DataSourceSeed("S", DataSourceKind.Bando, IntervalMinutes: 60, OptionsJson: """{"overlapDays":7}""");
        var ctx = ConnectorTestContext.Create(new FixturePoliteFetcher(), seed, "t");
        Assert.Equal(7, ctx.GetOptions<PvlOptions>().OverlapDays);

        var bad = ConnectorTestContext.Create(new FixturePoliteFetcher(), seed, "t", optionsJson: """{"boh":1}""");
        Assert.Equal(ConnectorFailureKind.Config, Assert.Throws<ConnectorException>(() => bad.GetOptions<PvlOptions>()).Kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(10)]
    public void RequireRange_accepts_null_and_values_in_range(int? v) =>
        ConnectorOptions.RequireRange("maxPages", v, 1, 10);

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    [InlineData(-5)]
    public void RequireRange_rejects_out_of_range_with_Config(int v)
    {
        var ex = Assert.Throws<ConnectorException>(() => ConnectorOptions.RequireRange("maxPages", v, 1, 10));
        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
        Assert.Contains("maxPages", ex.Message);
    }

    [Fact]
    public void Require_throws_Config_only_when_false()
    {
        ConnectorOptions.Require(true, "ok");
        var ex = Assert.Throws<ConnectorException>(() => ConnectorOptions.Require(false, "manca cpv"));
        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
        Assert.Equal("manca cpv", ex.Message);
    }
}
