namespace PlainTextExtractor.Services.Security;

public interface IUrlSafetyValidator
{
    Task<UrlValidationResult> ValidateAsync(string? url, CancellationToken cancellationToken = default);
}
