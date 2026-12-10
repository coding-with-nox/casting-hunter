using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Tests.Connectors;

public class ConnectorOptionsJsonTests
{
    private sealed class SampleOptions
    {
        public int MaxPages { get; set; } = 5;
        public string? NutsPrefix { get; set; }
        public Destinatario? DefaultDestinatario { get; set; }
        public bool EmitLeads { get; set; }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Parse_empty_returns_defaults(string? json)
    {
        var o = ConnectorOptionsJson.Parse<SampleOptions>(json);
        Assert.Equal(5, o.MaxPages);
        Assert.Null(o.NutsPrefix);
    }

    [Fact]
    public void Parse_reads_camelCase_and_string_enums()
    {
        var o = ConnectorOptionsJson.Parse<SampleOptions>(
            """{"maxPages": 3, "nutsPrefix": "ITI", "defaultDestinatario": "Compagnia", "emitLeads": true}""");
        Assert.Equal(3, o.MaxPages);
        Assert.Equal("ITI", o.NutsPrefix);
        Assert.Equal(Destinatario.Compagnia, o.DefaultDestinatario);
        Assert.True(o.EmitLeads);
    }

    [Fact]
    public void Parse_tolerates_comments_and_trailing_commas()
    {
        var o = ConnectorOptionsJson.Parse<SampleOptions>("{ // nota\n \"maxPages\": 2, }");
        Assert.Equal(2, o.MaxPages);
    }

    [Fact]
    public void Parse_unknown_member_is_config_error()
    {
        var ex = Assert.Throws<ConnectorException>(() =>
            ConnectorOptionsJson.Parse<SampleOptions>("""{"maxPagess": 3}"""));
        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
        Assert.IsAssignableFrom<System.Text.Json.JsonException>(ex.InnerException);
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("""{"maxPages": "abc"}""")]
    [InlineData("""{"defaultDestinatario": "Boh"}""")]
    public void Parse_invalid_json_or_values_is_config_error(string json)
    {
        var ex = Assert.Throws<ConnectorException>(() => ConnectorOptionsJson.Parse<SampleOptions>(json));
        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
    }

    [Fact]
    public void Parse_json_null_literal_returns_defaults() =>
        Assert.Equal(5, ConnectorOptionsJson.Parse<SampleOptions>("null").MaxPages);
}
