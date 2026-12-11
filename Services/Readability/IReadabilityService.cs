using PlainTextExtractor.Models;

namespace PlainTextExtractor.Services.Readability;

public interface IReadabilityService
{
    Task<ReadableDocument> ExtractAsync(string html, string url);
}
