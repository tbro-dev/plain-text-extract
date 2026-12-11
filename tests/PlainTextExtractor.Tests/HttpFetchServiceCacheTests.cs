using System.Net;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using PlainTextExtractor.Services.Http;
using Xunit;

namespace PlainTextExtractor.Tests;

public sealed class HttpFetchServiceCacheTests
{
    private static readonly IPAddress PublicAddress = IPAddress.Parse("8.8.8.8");

    [Fact]
    public async Task FetchAsync_CachesSuccessfulPageContent()
    {
        var requestCount = 0;
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var client = CreateClient(_ =>
        {
            requestCount++;
            return HtmlResponse("<html>Cached page</html>");
        });
        var service = new HttpFetchService(client, cache);
        var uri = new Uri("https://example.test/article");

        var firstResult = await service.FetchAsync(uri, [PublicAddress]);
        var secondResult = await service.FetchAsync(uri, [PublicAddress]);

        Assert.Equal(1, requestCount);
        Assert.Equal("<html>Cached page</html>", firstResult.Content);
        Assert.Equal(firstResult, secondResult);
    }

    [Fact]
    public async Task FetchAsync_DoesNotCacheRedirects()
    {
        var requestCount = 0;
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var client = CreateClient(_ =>
        {
            requestCount++;
            var response = new HttpResponseMessage(HttpStatusCode.Redirect);
            response.Headers.Location = new Uri("https://example.test/next");
            return response;
        });
        var service = new HttpFetchService(client, cache);
        var uri = new Uri("https://example.test/article");

        await service.FetchAsync(uri, [PublicAddress]);
        await service.FetchAsync(uri, [PublicAddress]);

        Assert.Equal(2, requestCount);
    }

    [Fact]
    public async Task FetchAsync_RequiresValidatedAddressesEvenWhenPageIsCached()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var client = CreateClient(_ => HtmlResponse("cached"));
        var service = new HttpFetchService(client, cache);
        var uri = new Uri("https://example.test/article");
        await service.FetchAsync(uri, [PublicAddress]);

        await Assert.ThrowsAsync<ArgumentException>(() => service.FetchAsync(uri, []));
    }

    private static HttpClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) =>
        new(new StubHttpMessageHandler(responseFactory));

    private static HttpResponseMessage HtmlResponse(string content) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(content, Encoding.UTF8, "text/html")
    };

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responseFactory(request));
    }
}
