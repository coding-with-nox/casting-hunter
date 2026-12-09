using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Tests.Connectors;

public class ConnectorRegistryTests
{
    private sealed class FakeConnector(string type) : IDataSourceConnector
    {
        public string ConnectorType { get; } = type;
        public DataSourceKind Kind => DataSourceKind.Lead;
        public ConnectorOutputs Outputs => ConnectorOutputs.Lead;
        public IReadOnlyList<DataSourceSeed> Seeds => [];
        public void ValidateOptions(string? optionsJson) { }
        public async IAsyncEnumerable<ConnectorItem> FetchAsync(ConnectorContext ctx, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    [Fact]
    public void Get_resolves_case_insensitively()
    {
        var a = new FakeConnector("anac-pvl");
        var reg = new ConnectorRegistry([a, new FakeConnector("eu-sedia")]);
        Assert.Same(a, reg.Get("ANAC-PVL"));
        Assert.True(reg.TryGet("Eu-Sedia", out var b));
        Assert.Equal("eu-sedia", b.ConnectorType);
    }

    [Fact]
    public void TryGet_unknown_returns_false() =>
        Assert.False(new ConnectorRegistry([new FakeConnector("a")]).TryGet("nope", out _));

    [Fact]
    public void Get_unknown_is_config_error()
    {
        var ex = Assert.Throws<ConnectorException>(() => new ConnectorRegistry([]).Get("nope"));
        Assert.Equal(ConnectorFailureKind.Config, ex.Kind);
        Assert.Contains("nope", ex.Message);
    }

    [Fact]
    public void Duplicate_connector_type_fails_even_with_different_case() =>
        Assert.Throws<InvalidOperationException>(() =>
            new ConnectorRegistry([new FakeConnector("dup"), new FakeConnector("DUP")]));

    [Fact]
    public void All_lists_registered_connectors() =>
        Assert.Equal(2, new ConnectorRegistry([new FakeConnector("a"), new FakeConnector("b")]).All.Count);
}
