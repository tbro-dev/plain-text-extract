using System.Text.RegularExpressions;
using PlainTextExtractor.Models;

namespace PlainTextExtractor.Services.Export;

public sealed class MarkdownGenerator : IMarkdownGenerator
{
    public string Generate(ReadableDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var title = Regex.Replace(document.Title, @"\s+", " ").Trim();
        var content = document.TextContent.Trim();
        return string.IsNullOrEmpty(content) ? $"# {title}" : $"# {title}{Environment.NewLine}{Environment.NewLine}{content}";
    }
}
