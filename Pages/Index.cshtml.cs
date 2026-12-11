using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PlainTextExtractor.Models;
using PlainTextExtractor.Services.Extraction;
using PlainTextExtractor.Services.Results;
using PlainTextExtractor.Services.Search;

namespace PlainTextExtractor.Pages;

public class IndexModel(
    IExtractionResultStore resultStore,
    IContentExtractionService contentExtractionService,
    ISearchProvider searchProvider,
    ILogger<IndexModel> logger) : PageModel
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

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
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
        IReadOnlyList<ExtractionResult> results;
        string? message = null;

        if (!string.IsNullOrWhiteSpace(TargetUrl))
        {
            results = await contentExtractionService.ExtractBatchAsync([TargetUrl.Trim()], cancellationToken);
        }
        else
        {
            try
            {
                var searchResults = await searchProvider.SearchAsync(SearchKeywords!.Trim(), ResultsCount);
                results = await contentExtractionService.ExtractBatchAsync(
                    searchResults.Select(result => result.Url),
                    cancellationToken);
                if (searchResults.Count == 0)
                {
                    message = "The search provider returned no results.";
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Search provider request failed.");
                results = [];
                message = "Search is temporarily unavailable. Please try again later.";
            }
        }

        var resultId = resultStore.Store(new ExtractionBatchResult(source, results, message));
        return RedirectToPage("/Results/Index", new { id = resultId });
    }
}
