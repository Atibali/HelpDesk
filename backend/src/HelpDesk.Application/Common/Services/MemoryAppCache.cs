using System.Collections.Concurrent;
using HelpDesk.Application.Common.Interfaces;
using Microsoft.Extensions.Caching.Memory;

namespace HelpDesk.Application.Common.Services;

public sealed class MemoryAppCache(IMemoryCache cache) : IAppCache
{
    private static readonly ConcurrentDictionary<string, long> Versions = new();
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

    public async Task<T> GetOrCreateAsync<T>(string group, string key, TimeSpan duration, Func<Task<T>> factory)
    {
        var version = Versions.GetOrAdd(group, 0);
        var cacheKey = $"{group}:{version}:{key}";
        if (cache.TryGetValue(cacheKey, out T? value) && value is not null)
            return value;

        var gate = _locks.GetOrAdd(cacheKey, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        try
        {
            if (cache.TryGetValue(cacheKey, out value) && value is not null)
                return value;

            value = await factory();
            cache.Set(cacheKey, value, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = duration,
                Size = 1
            });
            return value;
        }
        finally
        {
            gate.Release();
        }
    }

    public void Invalidate(params string[] groups)
    {
        foreach (var group in groups)
            Versions.AddOrUpdate(group, 1, (_, current) => current + 1);
    }
}
