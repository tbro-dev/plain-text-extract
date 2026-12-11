namespace PlainTextExtractor.Services.Http;

public interface IHtmlDownloader
{
    Task<DownloadedHtml> DownloadAsync(string url, CancellationToken cancellationToken = default);
}
