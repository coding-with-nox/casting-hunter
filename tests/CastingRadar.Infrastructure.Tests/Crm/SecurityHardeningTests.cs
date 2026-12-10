using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CastingRadar.Infrastructure.Tests.Crm;

/// <summary>Host con un proxy noto (10.0.0.1): l'IP remoto simulato arriva dall'header X-Test-Remote.</summary>
public sealed class ProxyFactory : Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"proxy-tests-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["UsePostgres"] = "false",
            ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}",
            ["Keycloak:Enabled"] = "false",
            ["Network:KnownProxies:0"] = "10.0.0.1",
        }));
        builder.ConfigureServices(s => s.AddTransient<IStartupFilter, FakeRemoteFilter>());
    }

    private sealed class FakeRemoteFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (ctx, n) =>
            {
                ctx.Connection.RemoteIpAddress = IPAddress.Parse(ctx.Request.Headers["X-Test-Remote"].FirstOrDefault() ?? "10.0.0.1");
                await n();
            });
            next(app);
        };
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { File.Delete(_dbPath); } catch { /* best effort */ }
    }
}

public class ForwardedHeadersTests(ProxyFactory factory) : IClassFixture<ProxyFactory>
{
    private static HttpRequestMessage Feed(string remote, string? xff)
    {
        var r = new HttpRequestMessage(HttpMethod.Get, "/api/calendar/feed/nope.ics");
        r.Headers.Add("X-Test-Remote", remote);
        if (xff is not null) r.Headers.Add("X-Forwarded-For", xff);
        return r;
    }

    [Fact]
    public async Task RateLimit_UsesForwardedIp_FromKnownProxy()
    {
        var c = factory.CreateClient();
        for (var i = 0; i < 30; i++)
            Assert.Equal(HttpStatusCode.NotFound, (await c.SendAsync(Feed("10.0.0.1", "203.0.113.5"))).StatusCode);
        // Stesso client inoltrato: limitato. Altro client dietro lo stesso proxy: libero.
        Assert.Equal(HttpStatusCode.TooManyRequests, (await c.SendAsync(Feed("10.0.0.1", "203.0.113.5"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.SendAsync(Feed("10.0.0.1", "203.0.113.6"))).StatusCode);
    }

    [Fact]
    public async Task ForwardedFor_FromUnknownRemote_IsIgnored()
    {
        var c = factory.CreateClient();
        for (var i = 0; i < 30; i++)
            Assert.Equal(HttpStatusCode.NotFound, (await c.SendAsync(Feed("198.51.100.9", $"203.0.113.{100 + i}"))).StatusCode);
        // Lo spoofing dell'header non evita il limite: conta l'IP reale.
        Assert.Equal(HttpStatusCode.TooManyRequests, (await c.SendAsync(Feed("198.51.100.9", "203.0.113.250"))).StatusCode);
    }
}

public class WriterPolicyArchitectureTests(CrmFase2Factory factory) : IClassFixture<CrmFase2Factory>
{
    // Endpoint non-GET volutamente senza Writer (nessuno al momento).
    private static readonly string[] Exempt = [];

    [Fact]
    public void Every_non_get_api_endpoint_requires_Writer_policy()
    {
        var offenders = new List<string>();
        var count = 0;
        foreach (var ds in factory.Services.GetServices<EndpointDataSource>())
            foreach (var e in ds.Endpoints.OfType<RouteEndpoint>())
            {
                var path = "/" + (e.RoutePattern.RawText ?? "").TrimStart('/');
                if (!path.StartsWith("/api", StringComparison.OrdinalIgnoreCase)) continue;
                var methods = e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [];
                var writes = methods.Where(m => m is not ("GET" or "HEAD" or "OPTIONS")).ToList();
                if (writes.Count == 0 || Exempt.Contains(path)) continue;
                count++;
                if (!e.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(a => a.Policy == "Writer"))
                    offenders.Add($"{string.Join(",", writes)} {path}");
            }
        Assert.True(count > 20, "Nessun endpoint di scrittura trovato: test non significativo");
        Assert.True(offenders.Count == 0, "Endpoint senza policy Writer: " + string.Join("; ", offenders));
    }

    [Fact]
    public async Task PublicFeed_SendsNoStoreAndNoReferrer()
    {
        var res = await factory.CreateClient().GetAsync("/api/calendar/feed/nope.ics");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Equal("no-store, private", res.Headers.CacheControl?.ToString());
        Assert.Equal("no-referrer", res.Headers.GetValues("Referrer-Policy").Single());
    }
}
