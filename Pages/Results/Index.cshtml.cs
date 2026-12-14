using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PlainTextExtractor.Models;
using PlainTextExtractor.Services.Caching;
using PlainTextExtractor.Services.Export;
using PlainTextExtractor.Services.Results;

namespace PlainTextExtractor.Pages.Results;

public sealed class IndexModel(
    IExtractionResultStore resultStore,
    IMarkdownGenerator markdownGenerator,
    ExtractionMemoryCache memoryCache) : PageModel
{
    public ExtractionBatchResult? Batch { get; private set; }

    public IActionResult OnGet(Guid id)
    {
        if (!resultStore.TryGet(id, out var batch))
        {
            return NotFound();
        }

        Batch = batch;
        return Page();
    }

    public IActionResult OnPostStartAnotherRequest(Guid id)
    {
        if (resultStore.TryGet(id, out var batch) && batch is not null)
        {
            foreach (var result in batch.Results)
            {
                if (Uri.TryCreate(result.Url, UriKind.Absolute, out var uri))
                {
                    memoryCache.Remove(ExtractionCacheKeys.ForPage(uri));
                }
            }

            if (batch.TargetUrl is not null && Uri.TryCreate(batch.TargetUrl, UriKind.Absolute, out var targetUri))
            {
                memoryCache.Remove(ExtractionCacheKeys.ForPage(targetUri));
            }

            if (batch.SearchKeywords is not null)
            {
                memoryCache.Remove(ExtractionCacheKeys.ForSearch(batch.ResultsCount, batch.SearchKeywords.Trim()));
            }

            resultStore.Remove(id);
        }

        return RedirectToPage("/Index");
    }

    public IActionResult OnGetDownloadTxt(Guid id, int index)
    {
        if (!TryGetDocument(id, index, out var document))
        {
            return NotFound();
        }

        var content = $"{document.Title}{Environment.NewLine}{new string('-', 33)}{Environment.NewLine}{Environment.NewLine}{document.TextContent}";
        var fileName = $"{CreateSafeFileName(document.Title)}.txt";
        return File(Encoding.UTF8.GetBytes(content), "text/plain; charset=utf-8", fileName);
    }

    public IActionResult OnGetDownloadMarkdown(Guid id, int index)
    {
        if (!TryGetDocument(id, index, out var document))
        {
            return NotFound();
        }

        var content = markdownGenerator.Generate(document);
        var fileName = $"{CreateSafeFileName(document.Title)}.md";
        return File(Encoding.UTF8.GetBytes(content), "text/markdown; charset=utf-8", fileName);
    }

    private bool TryGetDocument(Guid id, int index, out ReadableDocument document)
    {
        if (resultStore.TryGet(id, out var batch) &&
            batch is not null &&
            index >= 0 && index < batch.Results.Count &&
            batch.Results[index] is { IsSuccess: true, Document: { } readableDocument })
        {
            document = readableDocument;
            return true;
        }

        document = null!;
        return false;
    }

    private static string CreateSafeFileName(string title)
    {
        var invalidCharacters = Path.GetInvalidFileNameChars();
        var safeTitle = new string(title.Select(character =>
            invalidCharacters.Contains(character) || character is '/' or '\\' ? '-' : character).ToArray());
        safeTitle = Regex.Replace(safeTitle.Trim(), @"\s+", "-");
        return string.IsNullOrWhiteSpace(safeTitle) ? "extracted-content" : safeTitle;
    }
}
