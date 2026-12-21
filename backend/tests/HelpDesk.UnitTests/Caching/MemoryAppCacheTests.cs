using HelpDesk.Application.Common.Services;
using Microsoft.Extensions.Caching.Memory;

namespace HelpDesk.UnitTests.Caching;

public sealed class MemoryAppCacheTests
{
    private static MemoryAppCache CreateCache() => new(new MemoryCache(new MemoryCacheOptions()));

    [Fact]
    public async Task GetOrCreateAsync_ReusesCachedValueUntilExpiration()
    {
        var cache = CreateCache();
        var calls = 0;
        Task<int> Factory() => Task.FromResult(Interlocked.Increment(ref calls));

        Assert.Equal(1, await cache.GetOrCreateAsync("dashboard-test", "admin", TimeSpan.FromSeconds(1), Factory));
        Assert.Equal(1, await cache.GetOrCreateAsync("dashboard-test", "admin", TimeSpan.FromSeconds(1), Factory));
        Assert.Equal(1, calls);

        await Task.Delay(TimeSpan.FromMilliseconds(1100));
        Assert.Equal(2, await cache.GetOrCreateAsync("dashboard-test", "admin", TimeSpan.FromSeconds(1), Factory));
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Invalidate_ForcesTheNextRequestToRecalculate()
    {
        var cache = CreateCache();
        var calls = 0;
        Task<int> Factory() => Task.FromResult(Interlocked.Increment(ref calls));

        Assert.Equal(1, await cache.GetOrCreateAsync("dashboard-update-test", "admin", TimeSpan.FromMinutes(1), Factory));
        cache.Invalidate("dashboard-update-test");
        Assert.Equal(2, await cache.GetOrCreateAsync("dashboard-update-test", "admin", TimeSpan.FromMinutes(1), Factory));
    }

    [Fact]
    public async Task GetOrCreateAsync_SeparatesDifferentUserAndDepartmentKeys()
    {
        var cache = CreateCache();
        var calls = 0;
        Task<int> Factory() => Task.FromResult(Interlocked.Increment(ref calls));

        var departmentOne = await cache.GetOrCreateAsync("dashboard-scope-test", "head:1:dept:10", TimeSpan.FromMinutes(1), Factory);
        var departmentTwo = await cache.GetOrCreateAsync("dashboard-scope-test", "head:2:dept:20", TimeSpan.FromMinutes(1), Factory);

        Assert.NotEqual(departmentOne, departmentTwo);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task GetOrCreateAsync_CoalescesConcurrentMisses()
    {
        var cache = CreateCache();
        var calls = 0;
        async Task<int> Factory()
        {
            Interlocked.Increment(ref calls);
            await Task.Delay(40);
            return 42;
        }

        var requests = Enumerable.Range(0, 20)
            .Select(_ => cache.GetOrCreateAsync("dashboard-concurrency-test", "admin", TimeSpan.FromMinutes(1), Factory));
        var results = await Task.WhenAll(requests);

        Assert.All(results, result => Assert.Equal(42, result));
        Assert.Equal(1, calls);
    }
}
