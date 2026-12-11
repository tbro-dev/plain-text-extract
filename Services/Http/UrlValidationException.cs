namespace PlainTextExtractor.Services.Http;

public sealed class UrlValidationException(string message) : Exception(message);
