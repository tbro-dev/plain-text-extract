namespace PlainTextExtractor.Models;

public sealed record ExtractionResult(string Url, ReadableDocument? Document, string? ErrorMessage)
{
    public Guid Id { get; init; }

    public bool IsSuccess => Document is not null && ErrorMessage is null;
}
