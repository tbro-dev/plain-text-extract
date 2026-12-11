using System.Net;

namespace PlainTextExtractor.Services.Http;

public interface IHttpFetchService
{
    Task<HttpFetchResult> FetchAsync(
        Uri uri,
        IReadOnlyList<IPAddress> validatedAddresses,
        CancellationToken cancellationToken = default);
}
