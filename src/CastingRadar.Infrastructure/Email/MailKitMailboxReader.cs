using CastingRadar.Application.Crm;
using CastingRadar.Domain.Entities;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;
using MimeKit;

namespace CastingRadar.Infrastructure.Email;

/// <summary>
/// Lettore IMAP basato su MailKit. Solo lettura (cartella aperta in sola lettura, nessuna flag modificata) e
/// validazione del certificato TLS sempre attiva: non si imposta alcun ServerCertificateValidationCallback.
/// </summary>
public sealed class MailKitMailboxReader : IMailboxReader
{
    private static SecureSocketOptions Options(string security) =>
        security == ImapSettings.StartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.SslOnConnect;

    private static async Task<ImapClient> ConnectAsync(ImapConnectionInfo info, CancellationToken ct)
    {
        // SSRF: risolve una sola volta, valida e si connette all'IP validato (niente DNS rebinding); TLS validato sul nome host.
        var addresses = await ImapHostGuard.ResolveAllowedAsync(info.Host, info.Port, ct)
            ?? throw new InvalidOperationException("Destinazione IMAP non consentita.");
        var socket = await ConnectSocketAsync(addresses, info.Port, ct);
        var client = new ImapClient { Timeout = 30_000 };
        try
        {
            await client.ConnectAsync(socket, info.Host, info.Port, Options(info.Security), ct);
            await client.AuthenticateAsync(info.Username, info.Password, ct);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private static async Task<System.Net.Sockets.Socket> ConnectSocketAsync(
        IReadOnlyList<System.Net.IPAddress> addresses, int port, CancellationToken ct)
    {
        Exception? last = null;
        foreach (var a in addresses)
        {
            var socket = new System.Net.Sockets.Socket(a.AddressFamily, System.Net.Sockets.SocketType.Stream,
                System.Net.Sockets.ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(new System.Net.IPEndPoint(a, port), ct);
                return socket;
            }
            catch (System.Net.Sockets.SocketException ex) { socket.Dispose(); last = ex; }
        }
        throw new InvalidOperationException("Server IMAP non raggiungibile.", last);
    }

    public async Task TestAsync(ImapConnectionInfo info, string folder, CancellationToken ct)
    {
        using var client = await ConnectAsync(info, ct);
        var f = await client.GetFolderAsync(folder, ct);
        await f.OpenAsync(FolderAccess.ReadOnly, ct);
        await f.CloseAsync(false, ct);
        await client.DisconnectAsync(true, ct);
    }

    public async Task<IReadOnlyList<RawEmail>> FetchAsync(ImapConnectionInfo info, string folder, DateTime sinceUtc,
        int max, ISet<string> knownMessageIds, CancellationToken ct)
    {
        using var client = await ConnectAsync(info, ct);
        var f = await client.GetFolderAsync(folder, ct);
        await f.OpenAsync(FolderAccess.ReadOnly, ct);

        var uids = await f.SearchAsync(SearchQuery.DeliveredAfter(sinceUtc.Date), ct);
        // Le UID piu' alte sono le piu' recenti.
        var window = uids.OrderByDescending(u => u.Id).Take(max * 2).ToList();
        var result = new List<RawEmail>();
        if (window.Count > 0)
        {
            var summaries = await f.FetchAsync(window,
                MessageSummaryItems.UniqueId | MessageSummaryItems.Envelope | MessageSummaryItems.References, ct);
            foreach (var s in summaries.OrderByDescending(x => x.UniqueId.Id))
            {
                if (result.Count >= max) break;
                var env = s.Envelope;
                var id = env?.MessageId?.Trim('<', '>', ' ');
                if (string.IsNullOrEmpty(id) || knownMessageIds.Contains(id)) continue;

                var msg = await f.GetMessageAsync(s.UniqueId, ct);
                var from = env!.From.Mailboxes.FirstOrDefault();
                var refs = (s.References ?? []).Select(r => r.Trim('<', '>', ' ')).Where(r => r.Length > 0).ToList();
                result.Add(new RawEmail(
                    id, env.InReplyTo?.Trim('<', '>', ' '), refs, s.UniqueId.Id,
                    from?.Address ?? "", from?.Name,
                    env.To.Mailboxes.Concat(env.Cc.Mailboxes).Select(m => m.Address).Where(a => !string.IsNullOrEmpty(a)).ToList(),
                    env.Subject, (env.Date ?? DateTimeOffset.UtcNow).UtcDateTime, msg.TextBody ?? StripHtml(msg.HtmlBody)));
            }
        }
        await f.CloseAsync(false, ct);
        await client.DisconnectAsync(true, ct);
        return result;
    }

    private static string? StripHtml(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return null;
        var sb = new System.Text.StringBuilder(html.Length);
        var inTag = false;
        foreach (var ch in html)
        {
            if (ch == '<') inTag = true;
            else if (ch == '>') { inTag = false; sb.Append(' '); }
            else if (!inTag) sb.Append(ch);
        }
        return System.Net.WebUtility.HtmlDecode(sb.ToString());
    }
}
