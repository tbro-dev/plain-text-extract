using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PlainTextExtractor.Models;
using PlainTextExtractor.Pages;
using PlainTextExtractor.Services.Extraction;
using PlainTextExtractor.Services.Results;
using PlainTextExtractor.Services.Search;
using Xunit;

namespace PlainTextExtractor.Tests;

public sealed class IndexSubmissionTests
{
    [Fact]
    public async Task OnPostAsync_ExtractsDirectUrlAndRedirectsToStoredBatch()
    {
        var store = new InMemoryExtractionResultStore();
        var extraction = new FakeContentExtractionService(urls =>
            [new ExtractionResult(urls.Single(), new ReadableDocument("Article", "<p>Text</p>", "Text"), null)]);
        var search = new FakeSearchProvider((_, _) => throw new InvalidOperationException("Search must not run."));
        var page = new IndexModel(store, extraction, search, Options.Create(new BraveSearchOptions { ApiKey = "test-api-key" }), NullLogger<IndexModel>.Instance)
        {
            TargetUrl = " https://example.test/article "
        };

        var result = Assert.IsType<RedirectToPageResult>(await page.OnPostAsync(CancellationToken.None));
        var id = Assert.IsType<Guid>(result.RouteValues!["id"]);

        Assert.Equal("/Results/Index", result.PageName);
        Assert.Equal(["https://example.test/article"], extraction.RequestedUrls);
        Assert.True(store.TryGet(id, out var batch));
        Assert.Single(batch!.Results);
        Assert.True(batch.Results[0].IsSuccess);
    }

    [Fact]
    public async Task OnPostAsync_AddsHttpsSchemeToBareDomainAndSavesNormalizedUrl()
    {
        var store = new InMemoryExtractionResultStore();
        var extraction = new FakeContentExtractionService(urls =>
            [new ExtractionResult(urls.Single(), new ReadableDocument("Article", "<p>Text</p>", "Text"), null)]);
        var search = new FakeSearchProvider((_, _) => throw new InvalidOperationException("Search must not run."));
        var page = new IndexModel(store, extraction, search, Options.Create(new BraveSearchOptions { ApiKey = "test-api-key" }), NullLogger<IndexModel>.Instance)
        {
            TargetUrl = "  busymakingmedia.com/services "
        };

        var result = Assert.IsType<RedirectToPageResult>(await page.OnPostAsync(CancellationToken.None));
        var id = Assert.IsType<Guid>(result.RouteValues!["id"]);

        Assert.Equal(["https://busymakingmedia.com/services"], extraction.RequestedUrls);
        Assert.True(store.TryGet(id, out var batch));
        Assert.Equal("https://busymakingmedia.com/services", batch!.TargetUrl);
        Assert.Equal("https://busymakingmedia.com/services", batch.Source);
    }

    [Fact]
    public async Task OnPostAsync_PreservesBareDomainPortAndExplicitSchemes()
    {
        var store = new InMemoryExtractionResultStore();
        var extraction = new FakeContentExtractionService(urls =>
            [new ExtractionResult(urls.Single(), new ReadableDocument("Article", "<p>Text</p>", "Text"), null)]);
        var search = new FakeSearchProvider((_, _) => throw new InvalidOperationException("Search must not run."));
        var page = new IndexModel(store, extraction, search, Options.Create(new BraveSearchOptions { ApiKey = "test-api-key" }), NullLogger<IndexModel>.Instance)
        {
            TargetUrl = "example.com:8443/path"
        };

        await page.OnPostAsync(CancellationToken.None);

        Assert.Equal(["https://example.com:8443/path"], extraction.RequestedUrls);
    }

    [Fact]
    public async Task OnPostAsync_SearchesAndExtractsEveryResultUrl()
    {
        var store = new InMemoryExtractionResultStore();
        var extraction = new FakeContentExtractionService(urls => urls
            .Select(url => new ExtractionResult(url, new ReadableDocument("Found article", "<p>Text</p>", "Text"), null))
            .ToArray());
        var search = new FakeSearchProvider((query, count) =>
        {
            Assert.Equal("climate research", query);
            Assert.Equal(2, count);
            return
            [
                new SearchResult("First", "https://example.test/first", "First snippet"),
                new SearchResult("Second", "https://example.test/second", "Second snippet")
            ];
        });
        var page = new IndexModel(store, extraction, search, Options.Create(new BraveSearchOptions { ApiKey = "test-api-key" }), NullLogger<IndexModel>.Instance)
        {
            SearchKeywords = " climate research ",
            ResultsCount = 2
        };

        var result = Assert.IsType<RedirectToPageResult>(await page.OnPostAsync(CancellationToken.None));
        var id = Assert.IsType<Guid>(result.RouteValues!["id"]);

        Assert.Equal(
            ["https://example.test/first", "https://example.test/second"],
            extraction.RequestedUrls);
        Assert.True(store.TryGet(id, out var batch));
        Assert.Equal(2, batch!.Results.Count);
        Assert.Equal(2, batch.SuccessCount);
    }

    [Fact]
    public async Task OnPostAsync_RejectsKeywordSearchWhenApiKeyIsNotConfigured()
    {
        var store = new InMemoryExtractionResultStore();
        var extraction = new FakeContentExtractionService(_ => []);
        var search = new FakeSearchProvider((_, _) => throw new InvalidOperationException("Search must not run."));
        var page = new IndexModel(store, extraction, search, Options.Create(new BraveSearchOptions()), NullLogger<IndexModel>.Instance)
        {
            SearchKeywords = "query"
        };

        var result = Assert.IsType<PageResult>(await page.OnPostAsync(CancellationToken.None));

        Assert.False(page.ModelState.IsValid);
        Assert.Contains(page.ModelState[nameof(IndexModel.SearchKeywords)]!.Errors,
            error => error.ErrorMessage.Contains("API key is not configured", StringComparison.Ordinal));
        Assert.Empty(extraction.RequestedUrls);
    }

    private sealed class FakeContentExtractionService(Func<IReadOnlyList<string>, IReadOnlyList<ExtractionResult>> extract) : IContentExtractionService
    {
        public List<string> RequestedUrls { get; } = [];

        public Task<IReadOnlyList<ExtractionResult>> ExtractBatchAsync(
            IEnumerable<string> urls,
            CancellationToken cancellationToken = default)
        {
            var requestedUrls = urls.ToArray();
            RequestedUrls.AddRange(requestedUrls);
            return Task.FromResult(extract(requestedUrls));
        }
    }

    private sealed class FakeSearchProvider(Func<string, int, List<SearchResult>> search) : ISearchProvider
    {
        public Task<List<SearchResult>> SearchAsync(string query, int count) => Task.FromResult(search(query, count));
    }
}
