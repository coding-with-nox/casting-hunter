using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Notifications;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;

namespace CastingRadar.Infrastructure.Tests.Notifications;

/// <summary>
/// Only the "nothing is sent" paths are testable: the Telegram client is created internally
/// (new TelegramBotClient) and is not injectable, so positive paths would hit the network.
/// </summary>
public class TelegramNotificationServiceTests
{
    private const string Token = "123456:TEST-token";

    private static CastingCall Call() => CastingCall.Create(
        "Title", "Desc", "https://example.com/c", "src", CastingType.Film, SourceRegion.Italy);

    private static UserProfile Profile(string? chatId)
    {
        var p = UserProfile.CreateDefault();
        p.Update(null, null, null, null, chatId);
        return p;
    }

    private static (TelegramNotificationService Svc, Mock<IUserProfileRepository> Repo, Mock<ILogger<TelegramNotificationService>> Log)
        Build(Dictionary<string, string?> config, UserProfile profile)
    {
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(config).Build();
        var repo = new Mock<IUserProfileRepository>();
        repo.Setup(r => r.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(profile);
        var log = new Mock<ILogger<TelegramNotificationService>>();
        return (new TelegramNotificationService(cfg, repo.Object, log.Object), repo, log);
    }

    private static void VerifyNoErrorLogged(Mock<ILogger<TelegramNotificationService>> log) =>
        log.Verify(l => l.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Never);

    [Fact]
    public async Task SendAsync_NoChatIdInProfileNorConfig_SkipsWithoutThrowing()
    {
        var (svc, repo, log) = Build(new() { ["CastingRadar:Telegram:BotToken"] = Token }, Profile(null));

        await svc.SendAsync(Call());

        repo.Verify(r => r.GetAsync(It.IsAny<CancellationToken>()), Times.Once);
        VerifyNoErrorLogged(log);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SendAsync_BlankProfileChatIdAndNoConfig_SkipsWithoutThrowing(string blank)
    {
        var (svc, _, log) = Build(new() { ["CastingRadar:Telegram:BotToken"] = Token }, Profile(blank));

        await svc.SendAsync(Call());

        VerifyNoErrorLogged(log);
    }

    [Fact]
    public async Task SendAsync_BlankProfileChatIdAndBlankConfig_SkipsWithoutThrowing()
    {
        var (svc, _, log) = Build(new()
        {
            ["CastingRadar:Telegram:BotToken"] = Token,
            ["CastingRadar:Telegram:ChatId"] = "  "
        }, Profile(" "));

        await svc.SendAsync(Call());

        VerifyNoErrorLogged(log);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task SendAsync_MissingBotToken_SkipsEvenWithChatIdInProfileAndConfig(string? token)
    {
        var (svc, _, log) = Build(new()
        {
            ["CastingRadar:Telegram:BotToken"] = token,
            ["CastingRadar:Telegram:ChatId"] = "999"
        }, Profile("111"));

        await svc.SendAsync(Call());

        VerifyNoErrorLogged(log);
    }

    private static IConfiguration Cfg(string? chatId) =>
        new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["CastingRadar:Telegram:ChatId"] = chatId }).Build();

    [Fact]
    public void ResolveChatId_ProfileWinsOverConfig() =>
        Assert.Equal("111", TelegramNotificationService.ResolveChatId(Profile("111"), Cfg("999")));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ResolveChatId_EmptyProfile_FallsBackToConfig(string? profileChatId) =>
        Assert.Equal("999", TelegramNotificationService.ResolveChatId(Profile(profileChatId), Cfg("999")));

    [Fact]
    public void ResolveChatId_NullProfile_FallsBackToConfig() =>
        Assert.Equal("999", TelegramNotificationService.ResolveChatId(null, Cfg("999")));

    [Fact]
    public void ResolveChatId_TrimsProfileValue() =>
        Assert.Equal("111", TelegramNotificationService.ResolveChatId(Profile("  111 "), Cfg("999")));

    [Fact]
    public void ResolveChatId_TrimsConfigValue() =>
        Assert.Equal("999", TelegramNotificationService.ResolveChatId(Profile(null), Cfg("  999 ")));

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("  ", "  ")]
    public void ResolveChatId_BothEmpty_ReturnsNull(string? profileChatId, string? configChatId) =>
        Assert.Null(TelegramNotificationService.ResolveChatId(Profile(profileChatId), Cfg(configChatId)));

    [Fact]
    public void ResolveChatId_NullProfileAndEmptyConfig_ReturnsNull() =>
        Assert.Null(TelegramNotificationService.ResolveChatId(null, Cfg(null)));
}
