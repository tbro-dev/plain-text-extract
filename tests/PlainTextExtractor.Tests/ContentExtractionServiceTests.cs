using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using PlainTextExtractor.Models;
using PlainTextExtractor.Services.Extraction;
using PlainTextExtractor.Services.Http;
using PlainTextExtractor.Services.Readability;
using PlainTextExtractor.Services.Sanitization;
using Xunit;

namespace PlainTextExtractor.Tests;

public sealed class ContentExtractionServiceTests
{
    [Fact]
    public async Task ExtractBatchAsync_ExtractsAndSanitizesEachUrl()
    {
        var downloader = new FakeHtmlDownloader(url => Task.FromResult(
            new DownloadedHtml($"<article>{new Uri(url).Segments.Last().Trim('/')}</article>", new Uri(url))));
        var readability = new FakeReadabilityService();
        var sanitizer = new HtmlTextSanitizationService();
        var service = CreateService(downloader, readability, sanitizer);

        var results = await service.ExtractBatchAsync(["https://example.test/one", "https://example.test/two"]);

        Assert.Equal(2, results.Count);
        Assert.All(results, result => Assert.True(result.IsSuccess));
        Assert.Equal("https://example.test/one", results[0].Url);
        Assert.Equal("Title one", results[0].Document!.Title);
        Assert.Equal("one", results[0].Document!.TextContent);
        Assert.Equal("https://example.test/two", results[1].Url);
        Assert.Equal("two", results[1].Document!.TextContent);
        Assert.Equal(
            ["https://example.test/one", "https://example.test/two"],
            downloader.RequestedUrls.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task ExtractBatchAsync_ContinuesAfterUrlFailureAndReportsIt()
    {
        var downloader = new FakeHtmlDownloader(url => url.Contains("127.0.0.1", StringComparison.Ordinal)
            ? Task.FromException<DownloadedHtml>(new InvalidOperationException("Blocked unsafe URL."))
            : Task.FromResult(new DownloadedHtml("<article>good</article>", new Uri(url))));
        var service = CreateService(downloader, new FakeReadabilityService(), new HtmlTextSanitizationService());

        var results = await service.ExtractBatchAsync(["http://127.0.0.1/", "https://example.test/good"]);

        Assert.Equal(2, results.Count);
        Assert.False(results[0].IsSuccess);
        Assert.Equal("This page could not be extracted. Please try another URL.", results[0].ErrorMessage);
        Assert.True(results[1].IsSuccess);
        Assert.Equal("good", results[1].Document!.TextContent);
    }

    [Fact]
    public async Task ExtractBatchAsync_ContinuesWhenReadabilityFailsForOneUrl()
    {
        var downloader = new FakeHtmlDownloader(url => Task.FromResult(new DownloadedHtml(
            url.EndsWith("/bad", StringComparison.Ordinal) ? "bad html" : "good html",
            new Uri(url))));
        var readability = new FakeReadabilityService("bad html");
        var service = CreateService(downloader, readability, new HtmlTextSanitizationService());

        var results = await service.ExtractBatchAsync(["https://example.test/bad", "https://example.test/good"]);

        Assert.False(results[0].IsSuccess);
        Assert.Equal("This page could not be extracted. Please try another URL.", results[0].ErrorMessage);
        Assert.True(results[1].IsSuccess);
    }

    [Fact]
    public async Task ExtractBatchAsync_ParallelizesWithinLimitAndPreservesInputOrder()
    {
        var activeDownloads = 0;
        var maximumActiveDownloads = 0;
        var downloader = new FakeHtmlDownloader(async url =>
        {
            var active = Interlocked.Increment(ref activeDownloads);
            UpdateMaximum(ref maximumActiveDownloads, active);
            try
            {
                await Task.Delay(50);
                return new DownloadedHtml($"<article>{new Uri(url).Segments.Last().Trim('/')}</article>", new Uri(url));
            }
            finally
            {
                Interlocked.Decrement(ref activeDownloads);
            }
        });
        var service = CreateService(downloader, new FakeReadabilityService(), new HtmlTextSanitizationService());
        var urls = Enumerable.Range(0, 12).Select(index => $"https://example.test/{index}").ToArray();

        var results = await service.ExtractBatchAsync(urls);

        Assert.Equal(urls.Length, results.Count);
        Assert.True(maximumActiveDownloads > 1);
        Assert.InRange(maximumActiveDownloads, 2, ContentExtractionService.MaxConcurrentExtractions);
        Assert.Equal(urls, results.Select(result => result.Url));
        Assert.Equal(Enumerable.Range(0, 12).Select(index => index.ToString()),
            results.Select(result => result.Document!.TextContent));
    }

    [Fact]
    public async Task ExtractBatchAsync_PropagatesCallerCancellation()
    {
        var downloader = new FakeHtmlDownloader(_ => Task.FromException<DownloadedHtml>(new OperationCanceledException("Cancelled.")));
        var service = CreateService(downloader, new FakeReadabilityService(), new HtmlTextSanitizationService());
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.ExtractBatchAsync(["https://example.test"], cancellationSource.Token));
    }

    private static ContentExtractionService CreateService(
        IHtmlDownloader downloader,
        IReadabilityService readability,
        ITextSanitizationService sanitizer) =>
        new(downloader, readability, sanitizer, NullLogger<ContentExtractionService>.Instance);

    private static void UpdateMaximum(ref int maximum, int value)
    {
        var current = Volatile.Read(ref maximum);
        while (value > current)
        {
            var observed = Interlocked.CompareExchange(ref maximum, value, current);
            if (observed == current)
            {
                return;
            }

            current = observed;
        }
    }

    private sealed class FakeHtmlDownloader(Func<string, Task<DownloadedHtml>> download) : IHtmlDownloader
    {
        public ConcurrentQueue<string> RequestedUrls { get; } = new();

        public Task<DownloadedHtml> DownloadAsync(string url, CancellationToken cancellationToken = default)
        {
            RequestedUrls.Enqueue(url);
            return download(url);
        }
    }

    private sealed class FakeReadabilityService(string? failingHtml = null) : IReadabilityService
    {
        public Task<ReadableDocument> ExtractAsync(string html, string url) =>
            string.Equals(html, failingHtml, StringComparison.Ordinal)
                ? Task.FromException<ReadableDocument>(new InvalidDataException("Readability failed."))
                : Task.FromResult(new ReadableDocument($"Title {new Uri(url).Segments.Last().Trim('/')}", $"<p>{html}</p>", html));
    }

}
