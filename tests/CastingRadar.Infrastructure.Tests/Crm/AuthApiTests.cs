using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace CastingRadar.Infrastructure.Tests.Crm;

public sealed class ApiKeyFactory : Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>
{
    public const string Key = "test-api-key-0123456789";
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"auth-tests-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["UsePostgres"] = "false",
            ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}",
            ["Keycloak:Enabled"] = "false",
            ["Auth:ApiKey"] = Key,
            ["App:PublicBaseUrl"] = "https://example.test/",
        }));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { File.Delete(_dbPath); } catch { /* best effort */ }
    }
}

public class AuthApiTests(ApiKeyFactory factory) : IClassFixture<ApiKeyFactory>
{
    private HttpClient WithKey()
    {
        var c = factory.CreateClient();
        c.DefaultRequestHeaders.Add("X-Api-Key", ApiKeyFactory.Key);
        return c;
    }

    [Fact]
    public async Task Without_header_returns_401_json()
    {
        var res = await factory.CreateClient().GetAsync("/api/crm/meta");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("unauthorized", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Wrong_key_returns_401_and_correct_key_200()
    {
        var bad = factory.CreateClient();
        bad.DefaultRequestHeaders.Add("X-Api-Key", "wrong");
        Assert.Equal(HttpStatusCode.Unauthorized, (await bad.GetAsync("/api/crm/meta")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await WithKey().GetAsync("/api/crm/meta")).StatusCode);
    }

    [Fact]
    public async Task Exempt_routes_need_no_key()
    {
        var c = factory.CreateClient();
        var status = await c.GetAsync("/api/auth/status");
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        Assert.Equal("apikey", (await status.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("mode").GetString());
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/health")).StatusCode);
        // Feed con token errato: 404 (non 401), cioe' la rotta e' esente dalla chiave.
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync("/api/calendar/feed/nope.ics")).StatusCode);
    }

    [Fact]
    public async Task Calendar_feed_rotate_public_feed_old_token_and_disable()
    {
        var c = WithKey();
        var first = await c.GetFromJsonAsync<JsonElement>("/api/crm/settings/calendar-feed");
        Assert.False(first.GetProperty("enabled").GetBoolean());

        var r1 = await (await c.PostAsync("/api/crm/settings/calendar-feed/rotate", null)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(r1.GetProperty("enabled").GetBoolean());
        var url1 = r1.GetProperty("url").GetString()!;
        Assert.StartsWith("https://example.test/api/calendar/feed/", url1);
        var path1 = new Uri(url1).AbsolutePath;

        var after = await c.GetFromJsonAsync<JsonElement>("/api/crm/settings/calendar-feed");
        Assert.True(after.GetProperty("enabled").GetBoolean());
        Assert.Equal(JsonValueKind.Null, after.GetProperty("url").ValueKind);

        var anon = factory.CreateClient();
        var feed = await anon.GetAsync(path1);
        Assert.Equal(HttpStatusCode.OK, feed.StatusCode);
        Assert.Contains("text/calendar", feed.Content.Headers.ContentType!.ToString());
        Assert.Contains("BEGIN:VCALENDAR", await feed.Content.ReadAsStringAsync());

        var r2 = await (await c.PostAsync("/api/crm/settings/calendar-feed/rotate", null)).Content.ReadFromJsonAsync<JsonElement>();
        var path2 = new Uri(r2.GetProperty("url").GetString()!).AbsolutePath;
        Assert.NotEqual(path1, path2);
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync(path1)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync(path2)).StatusCode);

        Assert.True((await c.DeleteAsync("/api/crm/settings/calendar-feed")).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync(path2)).StatusCode);
        var off = await c.GetFromJsonAsync<JsonElement>("/api/crm/settings/calendar-feed");
        Assert.False(off.GetProperty("enabled").GetBoolean());
    }
}
