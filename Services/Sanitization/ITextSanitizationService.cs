namespace PlainTextExtractor.Services.Sanitization;

public interface ITextSanitizationService
{
    string Sanitize(string html);
}
