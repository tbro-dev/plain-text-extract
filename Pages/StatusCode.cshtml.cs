using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace PlainTextExtractor.Pages;

[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class StatusCodeModel : PageModel
{
    private static readonly IReadOnlyDictionary<int, (string Title, string Description)> StatusMessages =
        new Dictionary<int, (string, string)>
        {
            [StatusCodes.Status400BadRequest] = ("Bad request", "The request could not be understood."),
            [StatusCodes.Status401Unauthorized] = ("Sign in required", "You are not authorized to access this resource."),
            [StatusCodes.Status403Forbidden] = ("Access denied", "You do not have permission to access this resource."),
            [StatusCodes.Status404NotFound] = ("Page not found", "The requested page could not be found."),
            [StatusCodes.Status429TooManyRequests] = ("Too many requests", "Please wait a moment before trying again."),
            [StatusCodes.Status500InternalServerError] = ("Something went wrong", "The request could not be completed. Please try again later.")
        };

    public int StatusCode { get; private set; }

    public string Title { get; private set; } = "Request could not be completed";

    public string Description { get; private set; } = "Please try again later.";

    public IActionResult OnGet(int statusCode)
    {
        StatusCode = statusCode;
        if (StatusMessages.TryGetValue(statusCode, out var message))
        {
            Title = message.Title;
            Description = message.Description;
        }

        return Page();
    }
}
