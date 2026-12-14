namespace PlainTextExtractor.Services.Caching;

public static class ExtractionCacheKeys
{
    public static string ForPage(Uri uri) => $"page-content:{uri.AbsoluteUri}";

    public static string ForSearch(int count, string normalizedQuery) => $"brave-search:{count}:{normalizedQuery}";
}
