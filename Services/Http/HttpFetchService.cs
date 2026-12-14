using System.Net;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using PlainTextExtractor.Services.Caching;

namespace PlainTextExtractor.Services.Http;

public sealed class HttpFetchService(HttpClient httpClient, ExtractionMemoryCache memoryCache) : IHttpFetchService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);
    private const int MaxResponseSizeBytes = 10 * 1024 * 1024;

    public async Task<HttpFetchResult> FetchAsync(
        Uri uri,
        IReadOnlyList<IPAddress> validatedAddresses,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(uri);
        ArgumentNullException.ThrowIfNull(validatedAddresses);

        if (!uri.IsAbsoluteUri || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("Only absolute HTTP and HTTPS URLs are supported.", nameof(uri));
        }

        if (validatedAddresses.Count == 0)
        {
            throw new ArgumentException("At least one validated destination address is required.", nameof(validatedAddresses));
        }

        var cacheKey = ExtractionCacheKeys.ForPage(uri);
        if (memoryCache.TryGetValue(cacheKey, out HttpFetchResult? cachedResult))
        {
            return cachedResult!;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Options.Set(ValidatedAddressHttpRequestOptions.Addresses, validatedAddresses.ToArray());

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        if (IsRedirect(response.StatusCode))
        {
            return new HttpFetchResult(response.StatusCode, null, response.Headers.Location);
        }

        response.EnsureSuccessStatusCode();

        if (response.Content.Headers.ContentLength is > MaxResponseSizeBytes)
        {
            throw new InvalidDataException("The response exceeds the 10 MB size limit.");
        }

        await using var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var contentBuffer = new MemoryStream();
        var chunk = new byte[81920];
        var totalBytesRead = 0;

        while (true)
        {
            var bytesRead = await responseStream.ReadAsync(chunk, cancellationToken);
            if (bytesRead == 0)
            {
                break;
            }

            if (bytesRead > MaxResponseSizeBytes - totalBytesRead)
            {
                throw new InvalidDataException("The response exceeds the 10 MB size limit.");
            }

            await contentBuffer.WriteAsync(chunk.AsMemory(0, bytesRead), cancellationToken);
            totalBytesRead += bytesRead;
        }

        contentBuffer.Position = 0;
        var charset = response.Content.Headers.ContentType?.CharSet?.Trim('"');
        var encoding = string.IsNullOrWhiteSpace(charset) ? Encoding.UTF8 : Encoding.GetEncoding(charset);
        using var reader = new StreamReader(contentBuffer, encoding, detectEncodingFromByteOrderMarks: true);

        var result = new HttpFetchResult(response.StatusCode, await reader.ReadToEndAsync(cancellationToken), null);
        memoryCache.Set(cacheKey, result, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = CacheDuration,
            Size = result.Content!.Length * sizeof(char)
        });
        return result;
    }

    private static bool IsRedirect(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.MovedPermanently or
            HttpStatusCode.Found or
            HttpStatusCode.SeeOther or
            HttpStatusCode.TemporaryRedirect or
            HttpStatusCode.PermanentRedirect;
}
