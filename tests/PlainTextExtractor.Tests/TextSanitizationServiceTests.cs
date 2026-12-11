using PlainTextExtractor.Services.Sanitization;
using Xunit;

namespace PlainTextExtractor.Tests;

public sealed class TextSanitizationServiceTests
{
    private readonly HtmlTextSanitizationService _service = new();

    [Fact]
    public void Sanitize_PreservesHeadingsAndParagraphBoundaries()
    {
        const string html = "<main><h1> Article title </h1><p>First paragraph.</p><p>Second paragraph<br>continues here.</p></main>";

        var result = _service.Sanitize(html);

        Assert.Equal("Article title\n\nFirst paragraph.\n\nSecond paragraph\ncontinues here.", result);
    }

    [Fact]
    public void Sanitize_FormatsUnorderedAndOrderedLists()
    {
        const string html = "<ul><li>One</li><li>Two</li></ul><ol><li>First</li><li>Second</li></ol>";

        var result = _service.Sanitize(html);

        Assert.Equal("- One\n- Two\n\n1. First\n2. Second", result);
    }

    [Fact]
    public void Sanitize_FormatsTablesAsReadableRows()
    {
        const string html = "<table><tr><th>Name</th><th>Value</th></tr><tr><td>Alpha</td><td>1</td></tr></table>";

        var result = _service.Sanitize(html);

        Assert.Equal("Name | Value\nAlpha | 1", result);
    }

    [Fact]
    public void Sanitize_RemovesExecutableHiddenAndNoisyElements()
    {
        const string html = """
            <main>
              <script>alert('x')</script>
              <style>.hidden { display:none }</style>
              <nav>Navigation</nav>
              <div class="cookie-banner">Cookie notice</div>
              <div hidden>Hidden text</div>
              <div aria-hidden="true">Screen-reader hidden</div>
              <div style="visibility: hidden">Invisible text</div>
              <p>Visible content.</p>
            </main>
            """;

        var result = _service.Sanitize(html);

        Assert.Equal("Visible content.", result);
    }

    [Fact]
    public void Sanitize_DecodesEntitiesOnceAndNormalizesWhitespaceAndLineEndings()
    {
        const string html = "<p>  A&nbsp; &amp; B &amp;lt; C\r\n D  </p><p>\tNext   paragraph</p>";

        var result = _service.Sanitize(html);

        Assert.Equal("A & B &lt; C D\n\nNext paragraph", result);
        Assert.DoesNotContain('\r', result);
    }

    [Fact]
    public void Sanitize_ReturnsEmptyTextForOnlyExcludedContent()
    {
        const string html = "<script>run()</script><nav>Menu</nav><div hidden>Hidden</div>";

        var result = _service.Sanitize(html);

        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void Sanitize_RejectsNullInput()
    {
        Assert.Throws<ArgumentNullException>(() => _service.Sanitize(null!));
    }
}
