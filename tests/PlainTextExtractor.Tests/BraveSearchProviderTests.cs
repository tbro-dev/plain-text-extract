using System.Net;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using PlainTextExtractor.Services.Search;
using Xunit;

namespace PlainTextExtractor.Tests;

public sealed class BraveSearchProviderTests
{
    [Fact]
    public async Task SearchAsync_CollectsResultsAndSendsQueryAndApiKey()
    {
        HttpRequestMessage? capturedRequest = null;
        var client = CreateClient(request =>
        {
            capturedRequest = request;
            return JsonResponse("""
                {
                  "web": {
                    "results": [
                      { "title": "First result", "url": "https://example.test/one", "description": "First snippet" },
                      { "title": "Second result", "url": "https://example.test/two", "description": "Second snippet" }
                    ]
                  }
                }
                """);
        });
        var provider = CreateProvider(client);

        var results = await provider.SearchAsync("  plain text extraction  ", 2);

        Assert.Equal(2, results.Count);
        Assert.Equal("First result", results[0].Title);
        Assert.Equal("https://example.test/one", results[0].Url);
        Assert.Equal("First snippet", results[0].Snippet);
        Assert.Equal("Second result", results[1].Title);
        Assert.Equal("Second snippet", results[1].Snippet);
        Assert.NotNull(capturedRequest);
        Assert.Equal(HttpMethod.Get, capturedRequest.Method);
        Assert.Equal("plain text extraction", ReadQueryParameter(capturedRequest.RequestUri!, "q"));
        Assert.Equal("2", ReadQueryParameter(capturedRequest.RequestUri!, "count"));
        Assert.Equal("test-api-key", capturedRequest.Headers.GetValues("X-Subscription-Token").Single());
        Assert.Contains(capturedRequest.Headers.Accept, header => header.MediaType == "application/json");
    }

    [Fact]
    public async Task SearchAsync_CachesSuccessfulResultsByNormalizedQueryAndCount()
    {
        var requestCount = 0;
        var provider = CreateProvider(CreateClient(_ =>
        {
            requestCount++;
            return JsonResponse("""
                { "web": { "results": [ { "title": "Cached", "url": "https://example.test", "description": "Snippet" } ] } }
                """ );
        }));

        var firstResults = await provider.SearchAsync("  same query  ", 3);
        firstResults.Clear();
        var secondResults = await provider.SearchAsync("same query", 3);

        Assert.Equal(1, requestCount);
        Assert.Single(secondResults);
        Assert.Equal("Cached", secondResults[0].Title);
    }

    [Fact]
    public async Task SearchAsync_ReturnsEmptyListForNoSearchResults()
    {
        var provider = CreateProvider(CreateClient(_ => JsonResponse("{\"web\":{\"results\":[]}}")));

        var results = await provider.SearchAsync("nothing found", 5);

        Assert.Empty(results);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(21)]
    public async Task SearchAsync_RejectsCountsOutsideRange(int count)
    {
        var provider = CreateProvider(CreateClient(_ => throw new InvalidOperationException("Request should not be sent.")));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => provider.SearchAsync("query", count));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SearchAsync_RejectsEmptyQueries(string? query)
    {
        var provider = CreateProvider(CreateClient(_ => throw new InvalidOperationException("Request should not be sent.")));

        await Assert.ThrowsAsync<ArgumentException>(() => provider.SearchAsync(query!, 5));
    }

    [Fact]
    public async Task SearchAsync_RequiresConfiguredApiKey()
    {
        var provider = new BraveSearchProvider(
            CreateClient(_ => throw new InvalidOperationException("Request should not be sent.")),
            Options.Create(new BraveSearchOptions()),
            new MemoryCache(new MemoryCacheOptions()));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => provider.SearchAsync("query", 5));

        Assert.Contains("Search:Brave:ApiKey", exception.Message);
    }

    [Fact]
    public async Task SearchAsync_PropagatesProviderHttpErrors()
    {
        var provider = CreateProvider(CreateClient(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));

        await Assert.ThrowsAsync<HttpRequestException>(() => provider.SearchAsync("query", 5));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"web\":{\"results\":[{\"url\":\"https://example.test\"}]}}")]
    public async Task SearchAsync_RejectsUnexpectedResponseShape(string json)
    {
        var provider = CreateProvider(CreateClient(_ => JsonResponse(json)));

        await Assert.ThrowsAsync<InvalidDataException>(() => provider.SearchAsync("query", 5));
    }

    private static BraveSearchProvider CreateProvider(HttpClient client) =>
        new(client, Options.Create(new BraveSearchOptions { ApiKey = "test-api-key" }), new MemoryCache(new MemoryCacheOptions()));

    private static HttpClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) =>
        new(new StubHttpMessageHandler(responseFactory));

    private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    private static string? ReadQueryParameter(Uri uri, string key)
    {
        var parameters = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
        var value = parameters.FirstOrDefault(parameter => parameter.StartsWith($"{key}=", StringComparison.Ordinal));
        return value is null ? null : Uri.UnescapeDataString(value[(key.Length + 1)..].Replace('+', ' '));
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responseFactory(request));
    }
}
