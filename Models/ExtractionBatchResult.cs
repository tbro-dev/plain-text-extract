namespace PlainTextExtractor.Models;

public sealed record ExtractionBatchResult(
    string Source,
    IReadOnlyList<ExtractionResult> Results,
    string? Message = null)
{
    public Guid Id { get; init; }

    public int SuccessCount => Results.Count(result => result.IsSuccess);
}
