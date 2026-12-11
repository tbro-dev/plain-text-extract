using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PlainTextExtractor.Models;
using PlainTextExtractor.Services.Results;

namespace PlainTextExtractor.Pages;

public class IndexModel(IExtractionResultStore resultStore) : PageModel
{
    [BindProperty]
    [Display(Name = "Target URL")]
    public string? TargetUrl { get; set; }

    [BindProperty]
    [Display(Name = "Search Keywords")]
    public string? SearchKeywords { get; set; }

    [BindProperty]
    [Display(Name = "Number of Search Results")]
    [Range(1, 20, ErrorMessage = "Choose between 1 and 20 results.")]
    public int ResultsCount { get; set; } = 5;

    public void OnGet()
    {
    }

    public IActionResult OnPost()
    {
        if (string.IsNullOrWhiteSpace(TargetUrl) && string.IsNullOrWhiteSpace(SearchKeywords))
        {
            ModelState.AddModelError(string.Empty, "Enter a target URL or search keywords.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var source = !string.IsNullOrWhiteSpace(TargetUrl)
            ? TargetUrl.Trim()
            : $"Search: {SearchKeywords!.Trim()}";
        var resultId = resultStore.Store(new ExtractionResult(
            source,
            null,
            "Request validation succeeded, but content extraction and search are not connected yet."));

        return RedirectToPage("/Results/Index", new { id = resultId });
    }
}
