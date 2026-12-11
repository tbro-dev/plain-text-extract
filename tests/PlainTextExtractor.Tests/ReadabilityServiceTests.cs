using PlainTextExtractor.Services.Readability;
using Xunit;

namespace PlainTextExtractor.Tests;

public sealed class ReadabilityServiceTests
{
    private readonly AngleSharpReadabilityService _service = new();

    [Fact]
    public async Task ExtractAsync_ExtractsArticleTitleAndContent()
    {
        const string html = """
            <!doctype html>
            <html>
              <head><title>Page title</title></head>
              <body>
                <nav><p>Navigation noise</p></nav>
                <main>
                  <article>
                    <h1>Article headline</h1>
                    <p>The main article paragraph.</p>
                    <h2>Details</h2>
                    <ul><li>An important item</li></ul>
                  </article>
                  <aside><p>Sidebar noise</p></aside>
                </main>
                <footer><p>Footer noise</p></footer>
              </body>
            </html>
            """;

        var result = await _service.ExtractAsync(html, "https://example.test/story");

        Assert.Equal("Article headline", result.Title);
        Assert.Contains("The main article paragraph.", result.ContentHtml);
        Assert.Contains("<h2>Details</h2>", result.ContentHtml);
        Assert.Contains("<li>An important item</li>", result.ContentHtml);
        Assert.DoesNotContain("Navigation noise", result.TextContent);
        Assert.DoesNotContain("Sidebar noise", result.TextContent);
        Assert.DoesNotContain("Footer noise", result.TextContent);
    }

    [Fact]
    public async Task ExtractAsync_UsesPageTitleAndRemovesHiddenAndNoisyContent()
    {
        const string html = """
            <html>
              <head><title>  Useful page title  </title></head>
              <body>
                <div class="cookie-banner"><p>Cookie banner</p></div>
                <div hidden><p>Hidden text</p></div>
                <div style="display: none"><p>Invisible text</p></div>
                <div id="article-content">
                  <p>This is the readable page content and it is long enough to be selected by the fallback.</p>
                  <p>Another paragraph contributes meaningful readable content.</p>
                </div>
              </body>
            </html>
            """;

        var result = await _service.ExtractAsync(html, "https://example.test/page");

        Assert.Equal("Useful page title", result.Title);
        Assert.Contains("readable page content", result.TextContent);
        Assert.DoesNotContain("Cookie banner", result.ContentHtml);
        Assert.DoesNotContain("Hidden text", result.ContentHtml);
        Assert.DoesNotContain("Invisible text", result.ContentHtml);
    }

    [Fact]
    public async Task ExtractAsync_FallsBackToPageHostWhenPageHasNoTitle()
    {
        const string html = "<html><body><main><p>Content without a title.</p></main></body></html>";

        var result = await _service.ExtractAsync(html, "https://example.test/article");

        Assert.Equal("example.test", result.Title);
        Assert.Contains("Content without a title.", result.TextContent);
    }

    [Fact]
    public async Task ExtractAsync_PrefersOpenGraphTitleWhenThereIsNoArticleHeading()
    {
        const string html = """
            <html>
              <head>
                <meta property="og:title" content="Open Graph title">
                <title>Browser title</title>
              </head>
              <body><main><p>Article body text.</p></main></body>
            </html>
            """;

        var result = await _service.ExtractAsync(html, "https://example.test/article");

        Assert.Equal("Open Graph title", result.Title);
    }
}
