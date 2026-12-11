using System.Net;

namespace PlainTextExtractor.Services.Security;

public sealed record UrlValidationResult(
    bool IsValid,
    string? ErrorMessage = null,
    IReadOnlyList<IPAddress>? ResolvedAddresses = null);
