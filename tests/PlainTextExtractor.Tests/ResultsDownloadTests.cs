using System.Text;
using Microsoft.AspNetCore.Mvc;
using PlainTextExtractor.Models;
using PlainTextExtractor.Pages.Results;
using PlainTextExtractor.Services.Results;
using Xunit;

namespace PlainTextExtractor.Tests;

public sealed class ResultsDownloadTests
{
    [Fact]
    public void OnGetDownloadTxt_ReturnsUtf8TextFileWithTitleAndContent()
    {
        var store = new InMemoryExtractionResultStore();
        var id = store.Store(new ExtractionResult(
            "https://example.test/article",
            new ReadableDocument("Example article", "<p>First line</p>", "First line\n\nSecond line"),
            null));
        var page = new IndexModel(store);

        var result = Assert.IsType<FileContentResult>(page.OnGetDownloadTxt(id));
        var content = Encoding.UTF8.GetString(result.FileContents);

        Assert.Equal("text/plain; charset=utf-8", result.ContentType);
        Assert.Equal("Example-article.txt", result.FileDownloadName);
        Assert.Equal($"Example article{Environment.NewLine}---------------------------------{Environment.NewLine}{Environment.NewLine}First line\n\nSecond line", content);
    }

    [Fact]
    public void OnGetDownloadTxt_SanitizesFilename()
    {
        var store = new InMemoryExtractionResultStore();
        var id = store.Store(new ExtractionResult(
            "https://example.test/article",
            new ReadableDocument("../private\\article: title", "<p>Text</p>", "Text"),
            null));
        var page = new IndexModel(store);

        var result = Assert.IsType<FileContentResult>(page.OnGetDownloadTxt(id));

        Assert.Equal("..-private-article--title.txt", result.FileDownloadName);
    }

    [Fact]
    public void OnGetDownloadTxt_ReturnsNotFoundForUnknownResult()
    {
        var page = new IndexModel(new InMemoryExtractionResultStore());

        Assert.IsType<NotFoundResult>(page.OnGetDownloadTxt(Guid.NewGuid()));
    }

    [Fact]
    public void OnGetDownloadTxt_ReturnsNotFoundForFailedExtraction()
    {
        var store = new InMemoryExtractionResultStore();
        var id = store.Store(new ExtractionResult("https://example.test", null, "Could not fetch page."));
        var page = new IndexModel(store);

        Assert.IsType<NotFoundResult>(page.OnGetDownloadTxt(id));
    }
}
