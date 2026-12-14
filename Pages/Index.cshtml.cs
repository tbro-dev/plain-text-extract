using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using PlainTextExtractor.Models;
using PlainTextExtractor.Services.Extraction;
using PlainTextExtractor.Services.Results;
using PlainTextExtractor.Services.Search;

namespace PlainTextExtractor.Pages;

public class IndexModel(
    IExtractionResultStore resultStore,
    IContentExtractionService contentExtractionService,
    ISearchProvider searchProvider,
    IOptions<BraveSearchOptions> searchOptions,
    ILogger<IndexModel> logger) : PageModel
{
    [BindProperty]
    [Display(Name = "Target URL")]
    public string? TargetUrl { get; set; }

    public bool IsSearchEnabled => !string.IsNullOrWhiteSpace(searchOptions.Value.ApiKey);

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
        else if (string.IsNullOrWhiteSpace(TargetUrl) && !IsSearchEnabled)
        {
            ModelState.AddModelError(nameof(SearchKeywords), "Keyword search is unavailable because a Brave Search API key is not configured.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var normalizedTargetUrl = string.IsNullOrWhiteSpace(TargetUrl)
            ? null
            : AddHttpsSchemeIfMissing(TargetUrl.Trim());
        var source = normalizedTargetUrl ?? $"Search: {SearchKeywords!.Trim()}";
        IReadOnlyList<ExtractionResult> results;
        string? message = null;

        if (normalizedTargetUrl is not null)
        {
            results = await contentExtractionService.ExtractBatchAsync([normalizedTargetUrl], cancellationToken);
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

        var batch = new ExtractionBatchResult(source, results, message)
        {
            TargetUrl = normalizedTargetUrl,
            SearchKeywords = normalizedTargetUrl is null ? SearchKeywords!.Trim() : null,
            ResultsCount = ResultsCount
        };
        var resultId = resultStore.Store(batch);
        return RedirectToPage("/Results/Index", new { id = resultId });
    }

    private static string AddHttpsSchemeIfMissing(string url)
    {
        var colonIndex = url.IndexOf(':');
        if (colonIndex > 0)
        {
            var separatorIndex = url.IndexOfAny(['/', '?', '#']);
            var scheme = url[..colonIndex];
            var hasSchemeSyntax = (separatorIndex < 0 || colonIndex < separatorIndex) &&
                                  char.IsAsciiLetter(scheme[0]) &&
                                  scheme.All(character => char.IsAsciiLetterOrDigit(character) || character is '+' or '-' or '.');
            var portText = url[(colonIndex + 1)..].Split(['/', '?', '#'], 2)[0];
            var isBareDomainWithPort = Uri.CheckHostName(scheme) == UriHostNameType.Dns &&
                                       portText.Length > 0 &&
                                       portText.All(char.IsAsciiDigit);
            if (hasSchemeSyntax && !isBareDomainWithPort)
            {
                return url;
            }
        }

        return $"https://{url}";
    }
}
