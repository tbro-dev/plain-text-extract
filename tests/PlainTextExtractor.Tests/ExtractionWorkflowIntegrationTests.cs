using System.Net;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http;
using PlainTextExtractor.Models;
using PlainTextExtractor.Services.Http;
using PlainTextExtractor.Services.Search;
using Xunit;

namespace PlainTextExtractor.Tests;

public sealed class ExtractionWorkflowIntegrationTests
{
    [Fact]
    public async Task UrlSubmission_RendersExtractedContentAndServesTxtAndMarkdownDownloads()
    {
        await using var factory = new ExtractionApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = true,
            HandleCookies = true
        });

        using var homePage = await client.GetAsync("/");
        var homeDocument = await new HtmlParser().ParseDocumentAsync(await homePage.Content.ReadAsStringAsync());
        Assert.True(homeDocument.QuerySelector("input[name='SearchKeywords']")?.HasAttribute("disabled"));
        Assert.True(homeDocument.QuerySelector("input[name='ResultsCount']")?.HasAttribute("disabled"));
        Assert.Contains("Brave Search API key is not configured", homeDocument.Body!.TextContent);

        using var resultPage = await SubmitFormAsync(client, new Dictionary<string, string>
        {
            ["TargetUrl"] = "https://example.test/article",
            ["SearchKeywords"] = "",
            ["ResultsCount"] = "5"
        });
        var resultHtml = await resultPage.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, resultPage.StatusCode);
        Assert.Contains("data-query-history-entry", resultHtml);
        Assert.Contains("data-target-url=\"https://example.test/article\"", resultHtml);
        Assert.Contains("Previous queries", resultHtml);
        Assert.Contains("Delete all", resultHtml);
        Assert.Contains("Start another request", resultHtml);
        Assert.Contains("StartAnotherRequest", resultHtml);
        Assert.Contains("Integration article", resultHtml);
        Assert.Contains("Extracted article text.", resultHtml);
        Assert.DoesNotContain("Navigation should be removed.", resultHtml);

        var parser = new HtmlParser();
        var document = await parser.ParseDocumentAsync(resultHtml);
        var sourceLink = document.QuerySelectorAll("a")
            .FirstOrDefault(link => link.TextContent.Contains("Open source", StringComparison.Ordinal));
        var txtLink = document.QuerySelectorAll("a")
            .FirstOrDefault(link => link.TextContent.Contains("Download TXT", StringComparison.Ordinal))?
            .GetAttribute("href");
        var markdownLink = document.QuerySelectorAll("a")
            .FirstOrDefault(link => link.TextContent.Contains("Download Markdown", StringComparison.Ordinal))?
            .GetAttribute("href");
        var copyButton = document.QuerySelector("button[data-copy-target]");
        var copyTargetId = copyButton?.GetAttribute("data-copy-target");
        Assert.NotNull(sourceLink);
        Assert.Equal("https://example.test/article", sourceLink!.GetAttribute("href"));
        Assert.Equal("_blank", sourceLink.GetAttribute("target"));
        Assert.Contains("noopener", sourceLink.GetAttribute("rel"));
        Assert.Contains("noreferrer", sourceLink.GetAttribute("rel"));
        Assert.NotNull(txtLink);
        Assert.NotNull(markdownLink);
        Assert.NotNull(copyButton);
        Assert.Contains("Copy text", copyButton!.TextContent);
        Assert.Contains("Extracted article text.", document.GetElementById(copyTargetId!)?.TextContent);
        Assert.NotNull(document.QuerySelector("[data-reader-page]"));
        Assert.Contains("Page 1 of 1", document.QuerySelector("[data-reader-progress]")?.TextContent);
        Assert.NotNull(document.QuerySelector("button[data-reader-previous]"));
        Assert.NotNull(document.QuerySelector("button[data-reader-next]"));
        Assert.NotNull(document.QuerySelector("input[data-reader-search-input]"));
        Assert.NotNull(document.QuerySelector("button[data-reader-match-previous]"));
        Assert.NotNull(document.QuerySelector("button[data-reader-match-next]"));
        Assert.NotNull(document.QuerySelector("[data-reader-search-status][aria-live='polite']"));

        using var txtResponse = await client.GetAsync(txtLink);
        var txt = await txtResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, txtResponse.StatusCode);
        Assert.Contains("Integration article", txt);
        Assert.Contains("Extracted article text.", txt);
        Assert.StartsWith("text/plain", txtResponse.Content.Headers.ContentType!.ToString());

        using var markdownResponse = await client.GetAsync(markdownLink);
        var markdown = await markdownResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, markdownResponse.StatusCode);
        Assert.StartsWith("# Integration article", markdown);
        Assert.Contains("Extracted article text.", markdown);
        Assert.StartsWith("text/markdown", markdownResponse.Content.Headers.ContentType!.ToString());
    }

    [Fact]
    public async Task KeywordSubmission_RendersSuccessAndPerUrlFailureInSameBatch()
    {
        await using var factory = new ExtractionApplicationFactory(enableSearch: true);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = true,
            HandleCookies = true
        });

        using var homePage = await client.GetAsync("/");
        var homeDocument = await new HtmlParser().ParseDocumentAsync(await homePage.Content.ReadAsStringAsync());
        Assert.False(homeDocument.QuerySelector("input[name='SearchKeywords']")?.HasAttribute("disabled"));
        Assert.Equal("true", homeDocument.QuerySelector("[data-query-history-form]")?.GetAttribute("data-search-enabled"));

        using var resultPage = await SubmitFormAsync(client, new Dictionary<string, string>
        {
            ["TargetUrl"] = "",
            ["SearchKeywords"] = "integration testing",
            ["ResultsCount"] = "2"
        });
        var resultHtml = await resultPage.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, resultPage.StatusCode);
        Assert.Contains("data-search-keywords=\"integration testing\"", resultHtml);
        Assert.Contains("data-results-count=\"2\"", resultHtml);
        Assert.Contains("1 of 2 pages extracted successfully.", resultHtml);
        Assert.Contains("Integration article", resultHtml);
        Assert.Contains("This page could not be extracted. Please try another URL.", resultHtml);
        Assert.DoesNotContain("Simulated page failure", resultHtml);
        Assert.Contains("Content could not be extracted", resultHtml);
    }

    [Fact]
    public async Task OutboundHttpClient_RetriesTransientServerErrors()
    {
        await using var factory = new RetryApplicationFactory();
        var fetchService = factory.Services.GetRequiredService<IHttpFetchService>();

        var result = await fetchService.FetchAsync(
            new Uri("https://example.test/retry"),
            [IPAddress.Parse("203.0.113.1")]);

        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.Contains("retried successfully", result.Content);
        Assert.Equal(2, factory.RequestCount);
    }

    [Fact]
    public async Task MissingPage_RendersSafeNotFoundStatusPage()
    {
        await using var factory = new ExtractionApplicationFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/missing-page");
        var responseHtml = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Page not found", responseHtml);
        Assert.DoesNotContain("Exception", responseHtml);
    }

    private static async Task<HttpResponseMessage> SubmitFormAsync(HttpClient client, Dictionary<string, string> formValues)
    {
        using var formPage = await client.GetAsync("/");
        formPage.EnsureSuccessStatusCode();
        var formHtml = await formPage.Content.ReadAsStringAsync();
        var document = await new HtmlParser().ParseDocumentAsync(formHtml);
        Assert.NotNull(document.QuerySelector("[data-request-progress][hidden]"));
        Assert.NotNull(document.QuerySelector("[data-request-progress-bar][role='progressbar']"));
        Assert.NotNull(document.QuerySelector("form[data-extraction-submit]"));
        var token = document.QuerySelector("input[name='__RequestVerificationToken']")?.GetAttribute("value");
        Assert.False(string.IsNullOrWhiteSpace(token));
        formValues["__RequestVerificationToken"] = token!;

        using var content = new FormUrlEncodedContent(formValues);
        return await client.PostAsync("/", content);
    }

    private sealed class ExtractionApplicationFactory(bool enableSearch = false) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("Search:Brave:ApiKey", enableSearch ? "test-api-key" : string.Empty);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IHtmlDownloader>();
                services.AddSingleton<IHtmlDownloader, FakeHtmlDownloader>();
                services.RemoveAll<ISearchProvider>();
                services.AddSingleton<ISearchProvider, FakeSearchProvider>();
            });
        }
    }

    private sealed class FakeHtmlDownloader : IHtmlDownloader
    {
        public Task<DownloadedHtml> DownloadAsync(string url, CancellationToken cancellationToken = default)
        {
            if (url.EndsWith("/fail", StringComparison.Ordinal))
            {
                throw new HttpRequestException("Simulated page failure.");
            }

            const string html = """
                <!doctype html>
                <html><head><title>Integration page</title></head>
                <body>
                  <nav><p>Navigation should be removed.</p></nav>
                  <main><article>
                    <h1>Integration article</h1>
                    <p>Extracted article text.</p>
                  </article></main>
                </body></html>
                """;
            return Task.FromResult(new DownloadedHtml(html, new Uri(url)));
        }
    }

    private sealed class RetryApplicationFactory : WebApplicationFactory<Program>
    {
        private int _requestCount;

        public int RequestCount => Volatile.Read(ref _requestCount);

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureTestServices(services =>
                services.ConfigureAll<HttpClientFactoryOptions>(options =>
                    options.HttpMessageHandlerBuilderActions.Add(handlerBuilder =>
                        handlerBuilder.PrimaryHandler = new RetryOnceHandler(() => Interlocked.Increment(ref _requestCount)))));
        }

        private sealed class RetryOnceHandler(Func<int> incrementRequestCount) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                var response = incrementRequestCount() == 1
                    ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                    : new HttpResponseMessage(HttpStatusCode.OK);
                response.Content = new StringContent("<html>retried successfully</html>");
                return Task.FromResult(response);
            }
        }
    }

    private sealed class FakeSearchProvider : ISearchProvider
    {
        public Task<List<SearchResult>> SearchAsync(string query, int count) => Task.FromResult(new List<SearchResult>
        {
            new("Good result", "https://example.test/good", "Good snippet"),
            new("Failing result", "https://example.test/fail", "Failure snippet")
        });
    }
}
