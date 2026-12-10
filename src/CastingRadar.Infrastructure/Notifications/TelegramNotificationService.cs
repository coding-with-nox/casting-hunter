using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace CastingRadar.Infrastructure.Notifications;

public class TelegramNotificationService(
    IConfiguration configuration,
    IUserProfileRepository profileRepository,
    ILogger<TelegramNotificationService> logger) : INotificationService
{
    private ITelegramBotClient? _botClient;
    private string? _chatId;

    private async Task<bool> TryInitializeAsync(CancellationToken ct)
    {
        var token = configuration["CastingRadar:Telegram:BotToken"];
        var profile = await profileRepository.GetAsync(ct);
        _chatId = ResolveChatId(profile, configuration);

        if (string.IsNullOrWhiteSpace(token) || _chatId is null)
        {
            logger.LogDebug("Telegram not configured — notifications skipped");
            return false;
        }

        _botClient ??= new TelegramBotClient(token);
        return true;
    }

    // Profile value wins; configuration is only a fallback when the profile is empty
    internal static string? ResolveChatId(UserProfile? profile, IConfiguration cfg)
    {
        var fromProfile = profile?.TelegramChatId?.Trim();
        if (!string.IsNullOrEmpty(fromProfile)) return fromProfile;
        var fromConfig = cfg["CastingRadar:Telegram:ChatId"]?.Trim();
        return string.IsNullOrEmpty(fromConfig) ? null : fromConfig;
    }

    public async Task SendAsync(CastingCall castingCall, CancellationToken cancellationToken = default)
    {
        if (!await TryInitializeAsync(cancellationToken)) return;

        var isPaidEmoji = castingCall.IsPaid ? "✅ Sì" : "❌ No";
        var deadline = castingCall.Deadline.HasValue
            ? castingCall.Deadline.Value.ToString("d MMMM yyyy")
            : "Non specificata";

        // Validate SourceUrl before embedding it (prevents Telegram Markdown injection)
        var safeUrl = IsValidHttpUrl(castingCall.SourceUrl) ? castingCall.SourceUrl : "#";

        var text = $"""
            🎬 *Nuovo Casting: {EscapeMarkdown(castingCall.Title)}*
            📍 Luogo: {EscapeMarkdown(castingCall.Location ?? "Non specificato")}
            🎭 Tipo: {castingCall.Type}
            💰 Retribuito: {isPaidEmoji}
            ⏰ Scadenza: {deadline}
            🔗 [Candidati ora]({safeUrl})
            """;

        try
        {
            await _botClient!.SendMessage(
                chatId: _chatId!,
                text: text,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send Telegram message for casting {Id}", castingCall.Id);
            throw;
        }
    }

    public async Task SendPageChangeAsync(string callName, string url, CancellationToken cancellationToken = default)
    {
        if (!await TryInitializeAsync(cancellationToken)) return;

        var safeUrl = IsValidHttpUrl(url) ? url : "#";
        var text = $"""
            🔔 *Cambio pagina: {EscapeMarkdown(callName)}*
            Da rivedere nel registro call ricorrenti.
            🔗 [Apri la pagina]({safeUrl})
            """;
        try
        {
            await _botClient!.SendMessage(
                chatId: _chatId!, text: text, parseMode: ParseMode.Markdown, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send Telegram page-change message for {Call}", callName);
            throw;
        }
    }

    private static string EscapeMarkdown(string text) =>
        text.Replace("*", "\\*").Replace("_", "\\_").Replace("[", "\\[").Replace("`", "\\`");

    private static bool IsValidHttpUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && !uri.IsLoopback
        && !IsPrivateIp(uri.Host);

    private static bool IsPrivateIp(string host)
    {
        // Block RFC-1918 / link-local ranges to prevent SSRF via Telegram links
        if (System.Net.IPAddress.TryParse(host, out var ip))
        {
            var bytes = ip.GetAddressBytes();
            return bytes[0] == 10
                || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                || (bytes[0] == 192 && bytes[1] == 168)
                || (bytes[0] == 169 && bytes[1] == 254); // link-local
        }
        return false;
    }
}
