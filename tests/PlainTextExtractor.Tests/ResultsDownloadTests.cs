using System.Text;
using Microsoft.AspNetCore.Mvc;
using PlainTextExtractor.Models;
using PlainTextExtractor.Pages.Results;
using PlainTextExtractor.Services.Export;
using PlainTextExtractor.Services.Results;
using Xunit;

namespace PlainTextExtractor.Tests;

public sealed class ResultsDownloadTests
{
    [Fact]
    public void OnGetDownloadTxt_ReturnsUtf8TextFileWithTitleAndContent()
    {
        var store = new InMemoryExtractionResultStore();
        var id = StoreResult(store, new ExtractionResult(
            "https://example.test/article",
            new ReadableDocument("Example article", "<p>First line</p>", "First line\n\nSecond line"),
            null));
        var page = CreatePage(store);

        var result = Assert.IsType<FileContentResult>(page.OnGetDownloadTxt(id, 0));
        var content = Encoding.UTF8.GetString(result.FileContents);

        Assert.Equal("text/plain; charset=utf-8", result.ContentType);
        Assert.Equal("Example-article.txt", result.FileDownloadName);
        Assert.Equal($"Example article{Environment.NewLine}---------------------------------{Environment.NewLine}{Environment.NewLine}First line\n\nSecond line", content);
    }

    [Fact]
    public void OnGetDownloadTxt_SanitizesFilename()
    {
        var store = new InMemoryExtractionResultStore();
        var id = StoreResult(store, new ExtractionResult(
            "https://example.test/article",
            new ReadableDocument("../private\\article: title", "<p>Text</p>", "Text"),
            null));
        var page = CreatePage(store);

        var result = Assert.IsType<FileContentResult>(page.OnGetDownloadTxt(id, 0));

        Assert.Equal("..-private-article--title.txt", result.FileDownloadName);
    }

    [Fact]
    public void OnGetDownloadMarkdown_ReturnsMarkdownFile()
    {
        var store = new InMemoryExtractionResultStore();
        var id = store.Store(new ExtractionBatchResult("https://example.test/article", [new ExtractionResult(
            "https://example.test/article",
            new ReadableDocument("Example article", "<p>First line</p>", "First line\n\n- A list item"),
            null)]));
        var page = CreatePage(store);

        var result = Assert.IsType<FileContentResult>(page.OnGetDownloadMarkdown(id, 0));

        Assert.Equal("text/markdown; charset=utf-8", result.ContentType);
        Assert.Equal("Example-article.md", result.FileDownloadName);
        Assert.Equal("# Example article" + Environment.NewLine + Environment.NewLine + "First line\n\n- A list item", Encoding.UTF8.GetString(result.FileContents));
    }

    [Fact]
    public void OnGetDownloadMarkdown_SanitizesFilename()
    {
        var store = new InMemoryExtractionResultStore();
        var id = StoreResult(store, new ExtractionResult(
            "https://example.test/article",
            new ReadableDocument("../private\\article: title", "<p>Text</p>", "Text"),
            null));
        var page = CreatePage(store);

        var result = Assert.IsType<FileContentResult>(page.OnGetDownloadMarkdown(id, 0));

        Assert.Equal("..-private-article--title.md", result.FileDownloadName);
    }

    [Fact]
    public void OnGetDownloadMarkdown_ReturnsNotFoundForFailedExtraction()
    {
        var store = new InMemoryExtractionResultStore();
        var id = StoreResult(store, new ExtractionResult("https://example.test", null, "Could not fetch page."));
        var page = CreatePage(store);

        Assert.IsType<NotFoundResult>(page.OnGetDownloadMarkdown(id, 0));
    }

    [Fact]
    public void OnGetDownloadTxt_ReturnsNotFoundForUnknownResult()
    {
        var page = CreatePage(new InMemoryExtractionResultStore());

        Assert.IsType<NotFoundResult>(page.OnGetDownloadTxt(Guid.NewGuid(), 0));
    }

    [Fact]
    public void OnGetDownloadTxt_ReturnsNotFoundForFailedExtraction()
    {
        var store = new InMemoryExtractionResultStore();
        var id = StoreResult(store, new ExtractionResult("https://example.test", null, "Could not fetch page."));
        var page = CreatePage(store);

        Assert.IsType<NotFoundResult>(page.OnGetDownloadTxt(id, 0));
    }

    private static Guid StoreResult(IExtractionResultStore store, ExtractionResult result) =>
        store.Store(new ExtractionBatchResult(result.Url, [result]));

    private static IndexModel CreatePage(IExtractionResultStore store) =>
        new(store, new MarkdownGenerator());
}
