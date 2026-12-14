using PlainTextExtractor.Services.Readability;
using PlainTextExtractor.Services.Sanitization;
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
    public async Task ExtractAsync_PreservesAllMainSectionsAndVisibleContactLabels()
    {
        const string html = """
            <!doctype html>
            <html>
              <head><title>Busy Making Media</title></head>
              <body>
                <nav><a href="#about">About navigation</a></nav>
                <main>
                  <section id="services">
                    <h2>Services</h2>
                    <article><h3>Video Services</h3><p>We create video content.</p></article>
                    <article><h3>Audio Services</h3><p>We provide audio services.</p></article>
                  </section>
                  <section id="about">
                    <h2>About</h2>
                    <article><h3>2009–2025</h3><p>Building expertise in production.</p></article>
                    <article><h3>July 2025</h3><p>The company was founded.</p></article>
                  </section>
                  <section>
                    <h2>Contact Us</h2>
                    <form>
                      <label for="name">Your Name</label><input id="name" />
                      <label for="message">Your Message</label><textarea id="message"></textarea>
                    </form>
                  </section>
                </main>
                <footer>Footer navigation</footer>
              </body>
            </html>
            """;

        var result = await _service.ExtractAsync(html, "https://example.test/");

        var sanitizedText = new HtmlTextSanitizationService().Sanitize(result.ContentHtml);

        Assert.Equal("Busy Making Media", result.Title);
        Assert.Contains("Video Services", sanitizedText);
        Assert.Contains("Audio Services", sanitizedText);
        Assert.Contains("2009–2025", sanitizedText);
        Assert.Contains("July 2025", sanitizedText);
        Assert.Contains("Your Name", sanitizedText);
        Assert.Contains("Your Message", sanitizedText);
        Assert.DoesNotContain("About navigation", sanitizedText);
        Assert.DoesNotContain("Footer navigation", sanitizedText);
    }

    [Fact]
    public async Task ExtractAsync_PreservesSiblingSectionsWhenArticleIsNestedInBody()
    {
        const string html = """
            <html>
              <body>
                <nav>Site navigation</nav>
                <section><h2>Services</h2><p>Video and audio production services.</p></section>
                <article>
                  <h1>About</h1>
                  <h2>2009–2025</h2>
                  <p>More than fifteen years of experience.</p>
                </article>
                <footer>Footer noise</footer>
              </body>
            </html>
            """;

        var result = await _service.ExtractAsync(html, "https://example.test/");

        Assert.Contains("Services", result.TextContent);
        Assert.Contains("Video and audio production services.", result.TextContent);
        Assert.Contains("About", result.TextContent);
        Assert.Contains("More than fifteen years of experience.", result.TextContent);
        Assert.DoesNotContain("Site navigation", result.TextContent);
        Assert.DoesNotContain("Footer noise", result.TextContent);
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
