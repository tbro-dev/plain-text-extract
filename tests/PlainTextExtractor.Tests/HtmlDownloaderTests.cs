using System.Net;
using PlainTextExtractor.Services.Http;
using PlainTextExtractor.Services.Security;
using Xunit;

namespace PlainTextExtractor.Tests;

public sealed class HtmlDownloaderTests
{
    private static readonly IPAddress PublicAddress = IPAddress.Parse("8.8.8.8");

    [Fact]
    public async Task DownloadAsync_ReturnsRawHtmlAndFinalUri()
    {
        var validator = new FakeUrlSafetyValidator(ValidResult(PublicAddress));
        var fetcher = new FakeHttpFetchService(new HttpFetchResult(HttpStatusCode.OK, "<html><body>Raw</body></html>", null));
        var downloader = new HtmlDownloader(validator, fetcher);

        var result = await downloader.DownloadAsync("https://example.test/article");

        Assert.Equal("<html><body>Raw</body></html>", result.Html);
        Assert.Equal(new Uri("https://example.test/article"), result.FinalUri);
        Assert.Equal([new Uri("https://example.test/article")], fetcher.RequestedUris);
        Assert.Equal([PublicAddress], fetcher.RequestedAddresses.Single());
    }

    [Fact]
    public async Task DownloadAsync_RejectsUnsafeUrlWithoutFetching()
    {
        var validator = new FakeUrlSafetyValidator(new UrlValidationResult(false, "Private destination."));
        var fetcher = new FakeHttpFetchService();
        var downloader = new HtmlDownloader(validator, fetcher);

        var exception = await Assert.ThrowsAsync<UrlValidationException>(
            () => downloader.DownloadAsync("https://example.test/article"));

        Assert.Equal("Private destination.", exception.Message);
        Assert.Empty(fetcher.RequestedUris);
    }

    [Fact]
    public async Task DownloadAsync_ValidatesAndPinsEveryRedirect()
    {
        var secondAddress = IPAddress.Parse("1.1.1.1");
        var validator = new FakeUrlSafetyValidator(ValidResult(PublicAddress), ValidResult(secondAddress));
        var fetcher = new FakeHttpFetchService(
            new HttpFetchResult(HttpStatusCode.Redirect, null, new Uri("https://other.test/final")),
            new HttpFetchResult(HttpStatusCode.OK, "<p>Final page</p>", null));
        var downloader = new HtmlDownloader(validator, fetcher);

        var result = await downloader.DownloadAsync("https://example.test/start");

        Assert.Equal("<p>Final page</p>", result.Html);
        Assert.Equal(new Uri("https://other.test/final"), result.FinalUri);
        Assert.Equal(
            ["https://example.test/start", "https://other.test/final"],
            validator.ValidatedUris);
        Assert.Equal([PublicAddress, secondAddress], fetcher.RequestedAddresses.Select(addresses => addresses.Single()));
    }

    [Fact]
    public async Task DownloadAsync_DoesNotFetchUnsafeRedirectTarget()
    {
        var validator = new FakeUrlSafetyValidator(
            ValidResult(PublicAddress),
            new UrlValidationResult(false, "Redirect points to a private address."));
        var fetcher = new FakeHttpFetchService(
            new HttpFetchResult(HttpStatusCode.Redirect, null, new Uri("http://127.0.0.1/admin")));
        var downloader = new HtmlDownloader(validator, fetcher);

        var exception = await Assert.ThrowsAsync<UrlValidationException>(
            () => downloader.DownloadAsync("https://example.test/start"));

        Assert.Equal("Redirect points to a private address.", exception.Message);
        Assert.Single(fetcher.RequestedUris);
    }

    [Fact]
    public async Task DownloadAsync_StopsAfterMaximumRedirects()
    {
        var validations = Enumerable.Repeat(ValidResult(PublicAddress), 6).ToArray();
        var validator = new FakeUrlSafetyValidator(validations);
        var redirects = Enumerable.Range(0, 6)
            .Select(index => new HttpFetchResult(
                HttpStatusCode.Redirect,
                null,
                new Uri($"https://example.test/{index + 1}")))
            .ToArray();
        var fetcher = new FakeHttpFetchService(redirects);
        var downloader = new HtmlDownloader(validator, fetcher);

        await Assert.ThrowsAsync<HttpRequestException>(() => downloader.DownloadAsync("https://example.test/0"));

        Assert.Equal(6, fetcher.RequestedUris.Count);
    }

    [Fact]
    public async Task DownloadAsync_RejectsNonHttpSchemesBeforeValidation()
    {
        var validator = new FakeUrlSafetyValidator(ValidResult(PublicAddress));
        var fetcher = new FakeHttpFetchService();
        var downloader = new HtmlDownloader(validator, fetcher);

        await Assert.ThrowsAsync<UrlValidationException>(() => downloader.DownloadAsync("file:///etc/passwd"));

        Assert.Empty(validator.ValidatedUris);
        Assert.Empty(fetcher.RequestedUris);
    }

    private static UrlValidationResult ValidResult(params IPAddress[] addresses) =>
        new(true, ResolvedAddresses: addresses);

    private sealed class FakeUrlSafetyValidator(params UrlValidationResult[] results) : IUrlSafetyValidator
    {
        private int _nextResultIndex;

        public List<string> ValidatedUris { get; } = [];

        public Task<UrlValidationResult> ValidateAsync(string? url, CancellationToken cancellationToken = default)
        {
            ValidatedUris.Add(url ?? string.Empty);
            return Task.FromResult(results[_nextResultIndex++]);
        }
    }

    private sealed class FakeHttpFetchService(params HttpFetchResult[] results) : IHttpFetchService
    {
        private int _nextResultIndex;

        public List<Uri> RequestedUris { get; } = [];
        public List<IReadOnlyList<IPAddress>> RequestedAddresses { get; } = [];

        public Task<HttpFetchResult> FetchAsync(
            Uri uri,
            IReadOnlyList<IPAddress> validatedAddresses,
            CancellationToken cancellationToken = default)
        {
            RequestedUris.Add(uri);
            RequestedAddresses.Add(validatedAddresses);
            return Task.FromResult(results[_nextResultIndex++]);
        }
    }
}
