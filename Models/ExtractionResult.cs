namespace PlainTextExtractor.Models;

public sealed record ExtractionResult(string Url, ReadableDocument? Document, string? ErrorMessage)
{
    public bool IsSuccess => Document is not null && ErrorMessage is null;
}
