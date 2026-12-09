using System.Net;
using System.Net.Sockets;

namespace CastingRadar.Infrastructure.Connectors.Runtime;

/// <summary>
/// Blocco SSRF: loopback, privati, link-local, CGNAT, multicast e non specificati sono rifiutati al momento della
/// connessione (quindi anche per redirect e per DNS che cambia), salvo host in allowlist (Scraping:AllowedPrivateHosts).
/// </summary>
public static class PrivateAddressGuard
{
    public static bool IsForbidden(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any)) return true;

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] == 10
                || (b[0] == 172 && b[1] is >= 16 and <= 31)
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254)
                || (b[0] == 100 && b[1] is >= 64 and <= 127)
                || b[0] == 0
                || b[0] >= 224;
        }
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var b = address.GetAddressBytes();
            return address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast
                || (b[0] & 0xFE) == 0xFC; // fc00::/7 unique local
        }
        return true;
    }

    /// <summary>ConnectCallback per SocketsHttpHandler: risolve, filtra e connette solo a indirizzi consentiti.</summary>
    public static Func<SocketsHttpConnectionContext, CancellationToken, ValueTask<Stream>> CreateConnectCallback(ScrapingOptions options) =>
        async (context, ct) =>
        {
            var host = context.DnsEndPoint.Host;
            var allowedHost = options.AllowedPrivateHosts.Contains(host, StringComparer.OrdinalIgnoreCase);
            var addresses = IPAddress.TryParse(host, out var literal)
                ? [literal]
                : await Dns.GetHostAddressesAsync(host, ct);

            var usable = addresses.Where(a => allowedHost || !IsForbidden(a)).ToList();
            if (usable.Count == 0)
                throw new Application.Connectors.ConnectorException(
                    Application.Connectors.ConnectorFailureKind.Blocked, $"Destinazione non consentita: {host}");

            Exception? last = null;
            foreach (var address in usable)
            {
                var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(new IPEndPoint(address, context.DnsEndPoint.Port), ct);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch (Exception ex) when (ex is SocketException)
                {
                    socket.Dispose();
                    last = ex;
                }
            }
            throw new HttpRequestException("Endpoint non raggiungibile", last);
        };
}
