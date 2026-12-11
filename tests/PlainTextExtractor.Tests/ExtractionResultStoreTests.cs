using PlainTextExtractor.Models;
using PlainTextExtractor.Services.Results;
using Xunit;

namespace PlainTextExtractor.Tests;

public sealed class ExtractionResultStoreTests
{
    [Fact]
    public void Store_AssignsAnIdAndReturnsTheStoredResult()
    {
        var store = new InMemoryExtractionResultStore();
        var result = new ExtractionResult(
            "https://example.test/article",
            new ReadableDocument("Example article", "<p>Text</p>", "Text"),
            null);

        var id = store.Store(result);

        Assert.NotEqual(Guid.Empty, id);
        Assert.True(store.TryGet(id, out var storedResult));
        Assert.NotNull(storedResult);
        Assert.Equal(id, storedResult.Id);
        Assert.Equal(result with { Id = id }, storedResult);
    }

    [Fact]
    public void TryGet_ReturnsFalseForUnknownId()
    {
        var store = new InMemoryExtractionResultStore();

        var found = store.TryGet(Guid.NewGuid(), out var result);

        Assert.False(found);
        Assert.Null(result);
    }

    [Fact]
    public void Store_RejectsNullResult()
    {
        var store = new InMemoryExtractionResultStore();

        Assert.Throws<ArgumentNullException>(() => store.Store(null!));
    }
}
