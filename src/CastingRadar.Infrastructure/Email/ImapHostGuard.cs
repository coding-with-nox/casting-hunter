using System.Net;
using CastingRadar.Application.Crm;
using CastingRadar.Infrastructure.Http;

namespace CastingRadar.Infrastructure.Email;

/// <summary>
/// Guardia SSRF per l'IMAP: solo porte 143/993 e host che risolvono esclusivamente a indirizzi pubblici
/// (riusa <see cref="PrivateAddressGuard"/>). Nessuna allowlist: loopback, reti private, link-local e metadata sono sempre rifiutati.
/// </summary>
public sealed class ImapHostGuard : IImapHostGuard
{
    public static readonly int[] AllowedPorts = [143, 993];

    /// <summary>Indirizzi risolti e tutti consentiti; null se porta/host non ammessi o non risolvibili.</summary>
    public static async Task<IReadOnlyList<IPAddress>?> ResolveAllowedAsync(string host, int port, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(host) || !AllowedPorts.Contains(port)) return null;
        host = host.Trim();
        IPAddress[] addresses;
        try
        {
            addresses = IPAddress.TryParse(host, out var literal) ? [literal] : await Dns.GetHostAddressesAsync(host, ct);
        }
        catch (System.Net.Sockets.SocketException) { return null; }
        // Basta un indirizzo vietato per rifiutare (evita DNS misti pubblico/privato).
        if (addresses.Length == 0 || addresses.Any(PrivateAddressGuard.IsForbidden)) return null;
        return addresses;
    }

    public async Task<bool> IsAllowedAsync(string host, int port, CancellationToken ct) =>
        await ResolveAllowedAsync(host, port, ct) is not null;
}
