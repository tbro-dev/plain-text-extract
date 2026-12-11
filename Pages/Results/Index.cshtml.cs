using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PlainTextExtractor.Models;
using PlainTextExtractor.Services.Results;

namespace PlainTextExtractor.Pages.Results;

public sealed class IndexModel(IExtractionResultStore resultStore) : PageModel
{
    public ExtractionResult? Result { get; private set; }

    public IActionResult OnGet(Guid id)
    {
        if (!resultStore.TryGet(id, out var result))
        {
            return NotFound();
        }

        Result = result;
        return Page();
    }

    public IActionResult OnGetDownloadTxt(Guid id)
    {
        if (!resultStore.TryGet(id, out var result) || result is null || !result.IsSuccess || result.Document is not { } document)
        {
            return NotFound();
        }

        var content = $"{document.Title}{Environment.NewLine}{new string('-', 33)}{Environment.NewLine}{Environment.NewLine}{document.TextContent}";
        var fileName = $"{CreateSafeFileName(document.Title)}.txt";
        return File(Encoding.UTF8.GetBytes(content), "text/plain; charset=utf-8", fileName);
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
