using System.Net;
using CastingRadar.Domain.Entities;
using CastingRadar.Infrastructure.Scrapers.Bandi;
using Microsoft.Extensions.Logging.Abstractions;
using CastingRadar.Infrastructure.Http;
using Moq;
using Polly.CircuitBreaker;

namespace CastingRadar.Infrastructure.Tests.Scrapers;

public class GenericTeatroBandoScraperTests
{
    private sealed class CountingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            return Task.FromResult(respond(request));
        }
    }

    private static GenericTeatroBandoScraper NewScraper(HttpMessageHandler handler)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(handler, disposeHandler: false));
        return new GenericTeatroBandoScraper(factory.Object, NullLogger<GenericTeatroBandoScraper>.Instance);
    }

    private static DataSource Source() =>
        DataSource.CreateBando("Teatro Test", "P2 - Teatri regionali", "https://teatro.example/", 17, true, true, "Toscana");

    [Fact]
    public async Task UnreachableHost_StopsAfterFirstRequest_AndThrows()
    {
        var handler = new CountingHandler(_ => throw new HttpRequestException("No such host is known."));

        await Assert.ThrowsAsync<HttpRequestException>(() => NewScraper(handler).ScrapeForSourceAsync(Source(), CancellationToken.None));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task UnreachableAfterFirstPage_StopsWithoutThrowing()
    {
        var handler = new CountingHandler(r => r.RequestUri!.AbsolutePath == "/"
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html><body>vuota</body></html>") }
            : throw new HttpRequestException("The SSL connection could not be established."));

        var items = await NewScraper(handler).ScrapeForSourceAsync(Source(), CancellationToken.None);

        Assert.Empty(items);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task OpenCircuit_IsReportedAsUnreachable()
    {
        var handler = new CountingHandler(_ => throw new BrokenCircuitException("The circuit is now open"));

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => NewScraper(handler).ScrapeForSourceAsync(Source(), CancellationToken.None));
        Assert.Null(ex.StatusCode);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public void CircuitBreaker_IsPerHost()
    {
        var a1 = ScraperHttpClientFactory.GetCircuitBreakerPolicy(new HttpRequestMessage(HttpMethod.Get, "https://a.example/x"));
        var a2 = ScraperHttpClientFactory.GetCircuitBreakerPolicy(new HttpRequestMessage(HttpMethod.Get, "https://A.example/y"));
        var b = ScraperHttpClientFactory.GetCircuitBreakerPolicy(new HttpRequestMessage(HttpMethod.Get, "https://b.example/"));

        Assert.Same(a1, a2);
        Assert.NotSame(a1, b);
    }

    [Fact]
    public async Task HttpStatusErrors_StillTryAllPaths()
    {
        var handler = new CountingHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var items = await NewScraper(handler).ScrapeForSourceAsync(Source(), CancellationToken.None);

        Assert.Empty(items);
        Assert.Equal(16, handler.Calls); // pagina base + 15 percorsi noti
    }
}
