using PlainTextExtractor.Models;
using PlainTextExtractor.Services.Results;
using Xunit;

namespace PlainTextExtractor.Tests;

public sealed class ExtractionResultStoreTests
{
    [Fact]
    public void Store_AssignsAnIdAndReturnsTheStoredBatch()
    {
        var store = new InMemoryExtractionResultStore();
        var batch = new ExtractionBatchResult(
            "Search: example",
            [new ExtractionResult("https://example.test/article", new ReadableDocument("Example article", "<p>Text</p>", "Text"), null)]);

        var id = store.Store(batch);

        Assert.NotEqual(Guid.Empty, id);
        Assert.True(store.TryGet(id, out var storedBatch));
        Assert.NotNull(storedBatch);
        Assert.Equal(id, storedBatch.Id);
        Assert.Equal(batch with { Id = id }, storedBatch);
        Assert.Equal(1, storedBatch.SuccessCount);
    }

    [Fact]
    public void TryGet_ReturnsFalseForUnknownId()
    {
        var store = new InMemoryExtractionResultStore();

        var found = store.TryGet(Guid.NewGuid(), out var batch);

        Assert.False(found);
        Assert.Null(batch);
    }

    [Fact]
    public void Remove_DeletesStoredBatch()
    {
        var store = new InMemoryExtractionResultStore();
        var id = store.Store(new ExtractionBatchResult("https://example.test", []));

        Assert.True(store.Remove(id));
        Assert.False(store.TryGet(id, out var batch));
        Assert.Null(batch);
        Assert.False(store.Remove(id));
    }

    [Fact]
    public void Store_RejectsNullBatch()
    {
        var store = new InMemoryExtractionResultStore();

        Assert.Throws<ArgumentNullException>(() => store.Store(null!));
    }
}
