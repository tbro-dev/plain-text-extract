using PlainTextExtractor.Models;
using PlainTextExtractor.Services.Http;
using PlainTextExtractor.Services.Readability;
using PlainTextExtractor.Services.Sanitization;

namespace PlainTextExtractor.Services.Extraction;

public sealed class ContentExtractionService(
    IHtmlDownloader htmlDownloader,
    IReadabilityService readabilityService,
    ITextSanitizationService textSanitizationService,
    ILogger<ContentExtractionService> logger) : IContentExtractionService
{
    public const int MaxConcurrentExtractions = 4;

    public async Task<IReadOnlyList<ExtractionResult>> ExtractBatchAsync(
        IEnumerable<string> urls,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(urls);
        cancellationToken.ThrowIfCancellationRequested();

        var urlList = urls.ToArray();
        var results = new ExtractionResult[urlList.Length];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, urlList.Length),
            new ParallelOptions
            {
                CancellationToken = cancellationToken,
                MaxDegreeOfParallelism = MaxConcurrentExtractions
            },
            async (index, token) =>
            {
                var url = urlList[index];
                try
                {
                    var downloaded = await htmlDownloader.DownloadAsync(url, token);
                    var readable = await readabilityService.ExtractAsync(downloaded.Html, downloaded.FinalUri.AbsoluteUri);
                    var plainText = textSanitizationService.Sanitize(readable.ContentHtml);
                    results[index] = new ExtractionResult(
                        downloaded.FinalUri.AbsoluteUri,
                        readable with { TextContent = plainText },
                        null);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    var host = Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : "invalid URL";
                    logger.LogWarning(exception, "Content extraction failed for host {Host}.", host);
                    results[index] = new ExtractionResult(
                        url,
                        null,
                        "This page could not be extracted. Please try another URL.");
                }
            });

        return results;
    }
}
