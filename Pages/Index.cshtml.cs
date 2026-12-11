using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace PlainTextExtractor.Pages;

public class IndexModel : PageModel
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

    public string? StatusMessage { get; private set; }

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

        StatusMessage = "Your request is valid. Content extraction and search will be available in a later stage.";
        return Page();
    }
}
