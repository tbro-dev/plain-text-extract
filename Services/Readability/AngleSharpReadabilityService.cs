using System.Text.RegularExpressions;
using AngleSharp;
using AngleSharp.Dom;
using PlainTextExtractor.Models;

namespace PlainTextExtractor.Services.Readability;

public sealed class AngleSharpReadabilityService : IReadabilityService
{
    private static readonly string[] NonContentSelectors =
    [
        "script", "style", "noscript", "template", "svg", "iframe", "nav", "footer", "aside",
        "button", "input", "select", "textarea"
    ];

    private static readonly Regex NoiseClassPattern = new(
        @"(?:^|[-_\s])(ad|ads|advert|banner|breadcrumb|cookie|comment|comments|footer|menu|nav|popup|promo|related|share|sidebar|social|subscribe|toolbar|tracking)(?:$|[-_\s])",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public async Task<ReadableDocument> ExtractAsync(string html, string url)
    {
        ArgumentNullException.ThrowIfNull(html);
        ArgumentNullException.ThrowIfNull(url);

        var context = BrowsingContext.New(Configuration.Default);
        var document = await context.OpenAsync(request => request.Content(html));
        var contentRoot = FindContentRoot(document);
        RemoveNonContentElements(contentRoot);

        var title = FirstNonEmpty(
            contentRoot.QuerySelector("h1")?.TextContent,
            document.QuerySelector("meta[property='og:title']")?.GetAttribute("content"),
            document.Title,
            new Uri(url, UriKind.Absolute).Host);

        return new ReadableDocument(title, contentRoot.InnerHtml, contentRoot.TextContent);
    }

    private static IElement FindContentRoot(IDocument document) =>
        document.QuerySelector("main, [role='main']") ?? document.Body ?? document.DocumentElement!;

    private static void RemoveNonContentElements(IElement contentRoot)
    {
        foreach (var element in contentRoot.QuerySelectorAll(string.Join(",", NonContentSelectors)).ToArray())
        {
            element.Remove();
        }

        foreach (var element in contentRoot.QuerySelectorAll("[hidden], [aria-hidden='true'], [style]").ToArray())
        {
            var style = element.GetAttribute("style")?.Replace(" ", string.Empty, StringComparison.Ordinal);
            if (element.HasAttribute("hidden") ||
                string.Equals(element.GetAttribute("aria-hidden"), "true", StringComparison.OrdinalIgnoreCase) ||
                (style is not null && (style.Contains("display:none", StringComparison.OrdinalIgnoreCase) ||
                                       style.Contains("visibility:hidden", StringComparison.OrdinalIgnoreCase))) ||
                IsNoiseElement(element))
            {
                element.Remove();
            }
        }

        foreach (var element in contentRoot.QuerySelectorAll("[class], [id]").ToArray())
        {
            if (IsNoiseElement(element))
            {
                element.Remove();
            }
        }
    }

    private static bool IsNoiseElement(IElement element)
    {
        var identifier = element.GetAttribute("id") ?? string.Empty;
        var classNames = (element.GetAttribute("class") ?? string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return NoiseClassPattern.IsMatch(identifier) || classNames.Any(className => NoiseClassPattern.IsMatch(className));
    }

    private static string FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim() ?? string.Empty;
}
