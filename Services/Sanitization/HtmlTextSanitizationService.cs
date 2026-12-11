using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace PlainTextExtractor.Services.Sanitization;

public sealed class HtmlTextSanitizationService : ITextSanitizationService
{
    private static readonly HashSet<string> ExcludedElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "script", "style", "noscript", "template", "svg", "iframe", "nav", "footer", "aside",
        "form", "button", "input", "select", "textarea"
    };

    private static readonly HashSet<string> BlockElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "address", "article", "blockquote", "caption", "dd", "div", "dl", "dt", "fieldset", "figcaption",
        "figure", "h1", "h2", "h3", "h4", "h5", "h6", "header", "hr", "main", "p", "section"
    };

    private static readonly Regex NoiseClassPattern = new(
        @"(?:^|[-_\s])(ad|ads|advert|banner|breadcrumb|cookie|comment|comments|footer|menu|nav|popup|promo|related|share|sidebar|social|subscribe|toolbar|tracking)(?:$|[-_\s])",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex HiddenStylePattern = new(
        @"(?:^|;)\s*(?:display\s*:\s*none|visibility\s*:\s*hidden)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public string Sanitize(string html)
    {
        ArgumentNullException.ThrowIfNull(html);

        var document = new HtmlParser().ParseDocument(html);
        var output = new StringBuilder();
        RenderChildren(document.Body ?? document.DocumentElement!, output);

        return NormalizeOutput(output.ToString());
    }

    private static void RenderChildren(IElement parent, StringBuilder output)
    {
        foreach (var child in parent.ChildNodes)
        {
            RenderNode(child, output);
        }
    }

    private static void RenderNode(INode node, StringBuilder output)
    {
        if (node is IText text)
        {
            AppendText(output, text.Data);
            return;
        }

        if (node is not IElement element || IsExcluded(element))
        {
            return;
        }

        var name = element.LocalName;
        if (name.Equals("br", StringComparison.OrdinalIgnoreCase))
        {
            AppendLineBreak(output);
            return;
        }

        if (name.Equals("ul", StringComparison.OrdinalIgnoreCase) || name.Equals("ol", StringComparison.OrdinalIgnoreCase))
        {
            RenderList(element, output, name.Equals("ol", StringComparison.OrdinalIgnoreCase));
            return;
        }

        if (name.Equals("table", StringComparison.OrdinalIgnoreCase))
        {
            AppendBlockBreak(output);
            foreach (var row in element.QuerySelectorAll("tr"))
            {
                var cells = row.Children.Where(cell => cell.LocalName is "td" or "th").ToArray();
                for (var index = 0; index < cells.Length; index++)
                {
                    if (index > 0)
                    {
                        AppendText(output, " | ");
                    }

                    RenderChildren(cells[index], output);
                }

                AppendLineBreak(output);
            }

            AppendBlockBreak(output);
            return;
        }

        if (name.Equals("tr", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (BlockElements.Contains(name))
        {
            AppendBlockBreak(output);
        }

        RenderChildren(element, output);

        if (BlockElements.Contains(name))
        {
            AppendBlockBreak(output);
        }
    }

    private static void RenderList(IElement list, StringBuilder output, bool ordered)
    {
        AppendBlockBreak(output);
        var itemNumber = 1;
        foreach (var item in list.Children.Where(child => child.LocalName.Equals("li", StringComparison.OrdinalIgnoreCase)))
        {
            AppendLineBreak(output);
            AppendText(output, ordered ? $"{itemNumber}. " : "- ");

            foreach (var child in item.ChildNodes)
            {
                if (child is IElement nestedList &&
                    (nestedList.LocalName.Equals("ul", StringComparison.OrdinalIgnoreCase) ||
                     nestedList.LocalName.Equals("ol", StringComparison.OrdinalIgnoreCase)))
                {
                    AppendLineBreak(output);
                    RenderNode(nestedList, output);
                }
                else
                {
                    RenderNode(child, output);
                }
            }

            AppendLineBreak(output);
            itemNumber++;
        }

        AppendBlockBreak(output);
    }

    private static bool IsExcluded(IElement element)
    {
        if (ExcludedElements.Contains(element.LocalName) || element.HasAttribute("hidden") ||
            string.Equals(element.GetAttribute("aria-hidden"), "true", StringComparison.OrdinalIgnoreCase) ||
            (element.GetAttribute("style") is { } style && HiddenStylePattern.IsMatch(style)))
        {
            return true;
        }

        var id = element.GetAttribute("id") ?? string.Empty;
        var classNames = (element.GetAttribute("class") ?? string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return NoiseClassPattern.IsMatch(id) || classNames.Any(className => NoiseClassPattern.IsMatch(className));
    }

    private static void AppendText(StringBuilder output, string text)
    {
        if (text.Length == 0)
        {
            return;
        }

        var hasLeadingWhitespace = char.IsWhiteSpace(text[0]);
        var hasTrailingWhitespace = char.IsWhiteSpace(text[^1]);
        var normalized = Regex.Replace(text, @"\s+", " ", RegexOptions.CultureInvariant).Trim();
        if (normalized.Length == 0)
        {
            return;
        }

        if (hasLeadingWhitespace && output.Length > 0 && output[^1] != '\n' && output[^1] != ' ')
        {
            output.Append(' ');
        }

        output.Append(normalized);
        if (hasTrailingWhitespace && output[^1] != '\n' && output[^1] != ' ')
        {
            output.Append(' ');
        }
    }

    private static void AppendLineBreak(StringBuilder output)
    {
        while (output.Length > 0 && output[^1] == ' ')
        {
            output.Length--;
        }

        if (output.Length > 0 && output[^1] != '\n')
        {
            output.Append('\n');
        }
    }

    private static void AppendBlockBreak(StringBuilder output)
    {
        AppendLineBreak(output);
        if (output.Length > 0 && output[^1] == '\n' && (output.Length < 2 || output[^2] != '\n'))
        {
            output.Append('\n');
        }
    }

    private static string NormalizeOutput(string text)
    {
        var normalizedLineEndings = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = normalizedLineEndings.Split('\n').Select(line => line.Trim());
        var normalized = string.Join('\n', lines);
        return Regex.Replace(normalized, @"\n{3,}", "\n\n", RegexOptions.CultureInvariant).Trim();
    }
}
