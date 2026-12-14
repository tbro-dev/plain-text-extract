using Microsoft.Extensions.Caching.Memory;

namespace PlainTextExtractor.Services.Caching;

public sealed class ExtractionMemoryCache : IDisposable
{
    private const long MaximumCacheSizeBytes = 128 * 1024 * 1024;
    private readonly MemoryCache _cache = new(new MemoryCacheOptions { SizeLimit = MaximumCacheSizeBytes });

    public bool TryGetValue<TItem>(object key, out TItem? value) => _cache.TryGetValue(key, out value);

    public void Set<TItem>(object key, TItem value, MemoryCacheEntryOptions options) => _cache.Set(key, value, options);

    public void Set<TItem>(object key, TItem value) =>
        _cache.Set(key, value, new MemoryCacheEntryOptions { Size = 1 });

    public void Remove(object key) => _cache.Remove(key);

    public void Dispose() => _cache.Dispose();
}
