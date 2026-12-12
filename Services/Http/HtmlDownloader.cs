using System.Net;
using PlainTextExtractor.Services.Security;

namespace PlainTextExtractor.Services.Http;

public sealed class HtmlDownloader(
    IUrlSafetyValidator urlSafetyValidator,
    IHttpFetchService httpFetchService) : IHtmlDownloader
{
    private const int MaxRedirects = 10;

    public async Task<DownloadedHtml> DownloadAsync(string url, CancellationToken cancellationToken = default)
    {
        var currentUri = ParseAbsoluteUri(url);

        for (var redirectCount = 0; ; redirectCount++)
        {
            var validation = await urlSafetyValidator.ValidateAsync(currentUri.AbsoluteUri, cancellationToken);
            var addresses = validation.ResolvedAddresses;
            if (!validation.IsValid || addresses is null || addresses.Count == 0)
            {
                throw new UrlValidationException(validation.ErrorMessage ?? "The URL did not resolve to a safe destination.");
            }

            var response = await httpFetchService.FetchAsync(currentUri, addresses, cancellationToken);
            if (!IsRedirect(response.StatusCode))
            {
                if (response.Content is null)
                {
                    throw new HttpRequestException("The server returned no HTML content.");
                }

                return new DownloadedHtml(response.Content, currentUri);
            }

            if (redirectCount >= MaxRedirects)
            {
                throw new HttpRequestException($"The URL exceeded the maximum of {MaxRedirects} redirects.");
            }

            if (response.RedirectLocation is null ||
                !Uri.TryCreate(currentUri, response.RedirectLocation, out var redirectUri))
            {
                throw new HttpRequestException("The server returned an invalid redirect location.");
            }

            currentUri = redirectUri;
        }
    }

    private static Uri ParseAbsoluteUri(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new UrlValidationException("Enter a valid absolute HTTP or HTTPS URL.");
        }

        return uri;
    }

    private static bool IsRedirect(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.MovedPermanently or
            HttpStatusCode.Found or
            HttpStatusCode.SeeOther or
            HttpStatusCode.TemporaryRedirect or
            HttpStatusCode.PermanentRedirect;
}
