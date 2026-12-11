using PlainTextExtractor.Models;

namespace PlainTextExtractor.Services.Search;

public interface ISearchProvider
{
    Task<List<SearchResult>> SearchAsync(string query, int count);
}
