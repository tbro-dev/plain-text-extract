using PlainTextExtractor.Models;

namespace PlainTextExtractor.Services.Export;

public interface IMarkdownGenerator
{
    string Generate(ReadableDocument document);
}
