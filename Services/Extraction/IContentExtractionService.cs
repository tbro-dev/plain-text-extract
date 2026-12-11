using PlainTextExtractor.Models;

namespace PlainTextExtractor.Services.Extraction;

public interface IContentExtractionService
{
    Task<IReadOnlyList<ExtractionResult>> ExtractBatchAsync(
        IEnumerable<string> urls,
        CancellationToken cancellationToken = default);
}
