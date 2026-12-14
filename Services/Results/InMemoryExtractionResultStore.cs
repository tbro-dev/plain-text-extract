using System.Collections.Concurrent;
using PlainTextExtractor.Models;

namespace PlainTextExtractor.Services.Results;

public sealed class InMemoryExtractionResultStore : IExtractionResultStore
{
    private static readonly TimeSpan ResultLifetime = TimeSpan.FromMinutes(30);
    private const int MaximumStoredResults = 100;

    private readonly ConcurrentDictionary<Guid, StoredResult> _results = new();
    private readonly object _gate = new();

    public Guid Store(ExtractionBatchResult batch)
    {
        ArgumentNullException.ThrowIfNull(batch);

        lock (_gate)
        {
            RemoveExpiredResults(DateTimeOffset.UtcNow);
            if (_results.Count >= MaximumStoredResults)
            {
                var oldest = _results.MinBy(entry => entry.Value.ExpiresAt);
                _results.TryRemove(oldest.Key, out _);
            }

            var id = Guid.NewGuid();
            _results[id] = new StoredResult(batch with { Id = id }, DateTimeOffset.UtcNow.Add(ResultLifetime));
            return id;
        }
    }

    public bool TryGet(Guid id, out ExtractionBatchResult? batch)
    {
        if (_results.TryGetValue(id, out var storedResult))
        {
            if (storedResult.ExpiresAt > DateTimeOffset.UtcNow)
            {
                batch = storedResult.Batch;
                return true;
            }

            _results.TryRemove(id, out _);
        }

        batch = null;
        return false;
    }

    public bool Remove(Guid id)
    {
        return _results.TryRemove(id, out _);
    }

    private void RemoveExpiredResults(DateTimeOffset now)
    {
        foreach (var entry in _results)
        {
            if (entry.Value.ExpiresAt <= now)
            {
                _results.TryRemove(entry.Key, out _);
            }
        }
    }

    private sealed record StoredResult(ExtractionBatchResult Batch, DateTimeOffset ExpiresAt);
}
