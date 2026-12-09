using System.Net;
using System.Net.Sockets;
using CastingRadar.Application.Connectors;
using CastingRadar.Infrastructure.Connectors.Runtime;

namespace CastingRadar.Infrastructure.Tests.Connectors.Runtime;

public class PrivateAddressGuardTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("127.8.9.10")]
    [InlineData("10.0.0.1")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.255")]
    [InlineData("192.168.1.1")]
    [InlineData("169.254.169.254")]   // metadata cloud
    [InlineData("100.64.0.1")]        // CGNAT
    [InlineData("100.127.255.254")]
    [InlineData("0.0.0.0")]
    [InlineData("0.1.2.3")]
    [InlineData("224.0.0.1")]         // multicast
    [InlineData("255.255.255.255")]
    [InlineData("::1")]
    [InlineData("::")]
    [InlineData("fe80::1")]           // link-local
    [InlineData("fc00::1")]           // unique local
    [InlineData("fd12:3456::1")]
    [InlineData("ff02::1")]           // multicast
    [InlineData("::ffff:127.0.0.1")]  // IPv4-mapped
    [InlineData("::ffff:10.1.2.3")]
    public void PrivateOrSpecial_IsForbidden(string ip) =>
        Assert.True(PrivateAddressGuard.IsForbidden(IPAddress.Parse(ip)));

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("93.184.216.34")]
    [InlineData("172.15.255.255")]    // appena fuori da 172.16/12
    [InlineData("172.32.0.1")]
    [InlineData("100.63.255.255")]    // appena fuori dal CGNAT
    [InlineData("100.128.0.1")]
    [InlineData("169.253.1.1")]
    [InlineData("223.255.255.255")]
    [InlineData("2606:4700:4700::1111")]
    [InlineData("::ffff:8.8.8.8")]
    public void PublicAddress_IsAllowed(string ip) =>
        Assert.False(PrivateAddressGuard.IsForbidden(IPAddress.Parse(ip)));

    // SocketsHttpConnectionContext ha costruttore interno: lo si crea per riflessione (nessuna rete coinvolta).
    private static SocketsHttpConnectionContext Context(string host, int port) =>
        (SocketsHttpConnectionContext)Activator.CreateInstance(
            typeof(SocketsHttpConnectionContext), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public, null, new object[] { new DnsEndPoint(host, port), new HttpRequestMessage() }, null)!;

    [Fact]
    public async Task ConnectCallback_LoopbackLiteral_IsBlocked()
    {
        var callback = PrivateAddressGuard.CreateConnectCallback(new ScrapingOptions());

        var ex = await Assert.ThrowsAsync<ConnectorException>(
            async () => await callback(Context("127.0.0.1", 9), CancellationToken.None));

        Assert.Equal(ConnectorFailureKind.Blocked, ex.Kind);
    }

    [Fact]
    public async Task ConnectCallback_PrivateLiteral_IsBlockedBeforeConnecting()
    {
        var callback = PrivateAddressGuard.CreateConnectCallback(new ScrapingOptions());

        var ex = await Assert.ThrowsAsync<ConnectorException>(
            async () => await callback(Context("10.255.255.1", 80), CancellationToken.None));

        Assert.Equal(ConnectorFailureKind.Blocked, ex.Kind);
    }

    [Fact]
    public async Task ConnectCallback_AllowlistedLoopbackHost_Connects()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var options = new ScrapingOptions { AllowedPrivateHosts = ["127.0.0.1"] };
        var callback = PrivateAddressGuard.CreateConnectCallback(options);

        var accept = listener.AcceptTcpClientAsync();
        await using var stream = await callback(Context("127.0.0.1", port), CancellationToken.None);
        using var accepted = await accept.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(accepted.Connected);
    }
}
