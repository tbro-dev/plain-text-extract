using PlainTextExtractor.Models;

namespace PlainTextExtractor.Services.Results;

public interface IExtractionResultStore
{
    Guid Store(ExtractionResult result);

    bool TryGet(Guid id, out ExtractionResult? result);
}
