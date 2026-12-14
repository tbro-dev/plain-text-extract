using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using PlainTextExtractor.Models;
using PlainTextExtractor.Services.Caching;

namespace PlainTextExtractor.Services.Search;

public sealed class BraveSearchProvider(
    HttpClient httpClient,
    IOptions<BraveSearchOptions> options,
    ExtractionMemoryCache memoryCache) : ISearchProvider
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);
    private const string SearchEndpoint = "https://api.search.brave.com/res/v1/web/search";

    public async Task<List<SearchResult>> SearchAsync(string query, int count)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            throw new ArgumentException("A search query is required.", nameof(query));
        }

        if (count is < 1 or > 20)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Search result count must be between 1 and 20.");
        }

        var apiKey = options.Value.ApiKey;
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Configure Search:Brave:ApiKey to use the Brave Search provider.");
        }

        var normalizedQuery = query.Trim();
        var cacheKey = ExtractionCacheKeys.ForSearch(count, normalizedQuery);
        if (memoryCache.TryGetValue(cacheKey, out SearchResult[]? cachedResults))
        {
            return cachedResults!.ToList();
        }

        var requestUri = QueryHelpers.AddQueryString(SearchEndpoint, new Dictionary<string, string?>
        {
            ["q"] = normalizedQuery,
            ["count"] = count.ToString(System.Globalization.CultureInfo.InvariantCulture)
        });

        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        request.Headers.Add("X-Subscription-Token", apiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        await using var responseStream = await response.Content.ReadAsStreamAsync();
        using var json = await JsonDocument.ParseAsync(responseStream);

        if (!json.RootElement.TryGetProperty("web", out var web) ||
            !web.TryGetProperty("results", out var results) ||
            results.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("The search provider returned an unexpected response format.");
        }

        var searchResults = new List<SearchResult>();
        foreach (var item in results.EnumerateArray())
        {
            var title = GetRequiredString(item, "title");
            var url = GetRequiredString(item, "url");
            var snippet = item.TryGetProperty("description", out var description) &&
                          description.ValueKind == JsonValueKind.String
                ? description.GetString() ?? string.Empty
                : string.Empty;

            searchResults.Add(new SearchResult(title, url, snippet));
        }

        var cacheSize = searchResults.Sum(result =>
            (long)(result.Title.Length + result.Url.Length + result.Snippet.Length) * sizeof(char));
        memoryCache.Set(cacheKey, searchResults.ToArray(), new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = CacheDuration,
            Size = cacheSize
        });
        return searchResults.ToList();
    }

    private static string GetRequiredString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property) ||
            property.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(property.GetString()))
        {
            throw new InvalidDataException($"The search provider returned a result without a valid '{propertyName}'.");
        }

        return property.GetString()!;
    }
}
