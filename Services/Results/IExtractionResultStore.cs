using PlainTextExtractor.Models;

namespace PlainTextExtractor.Services.Results;

public interface IExtractionResultStore
{
    Guid Store(ExtractionBatchResult batch);

    bool TryGet(Guid id, out ExtractionBatchResult? batch);

    bool Remove(Guid id);
}
