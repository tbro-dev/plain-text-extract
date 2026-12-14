namespace PlainTextExtractor.Models;

public sealed record ExtractionBatchResult(
    string Source,
    IReadOnlyList<ExtractionResult> Results,
    string? Message = null)
{
    public Guid Id { get; init; }

    public string? TargetUrl { get; init; }

    public string? SearchKeywords { get; init; }

    public int ResultsCount { get; init; } = 5;

    public int SuccessCount => Results.Count(result => result.IsSuccess);
}
