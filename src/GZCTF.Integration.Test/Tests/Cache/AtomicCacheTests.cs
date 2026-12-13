using GZCTF.Integration.Test.Base;
using GZCTF.Services.Cache;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GZCTF.Integration.Test.Tests.Cache;

[Collection(nameof(IntegrationTestCollection))]
public class AtomicCacheTests(GZCTFApplicationFactory factory)
{
    [Fact]
    public async Task AtomicCacheOperations_ShouldBeConsistent()
    {
        using var scope = factory.Services.CreateScope();
        var cache = scope.ServiceProvider.GetRequiredService<IAtomicCache>();
        var token = TestContext.Current.CancellationToken;
        var prefix = $"atomic-test:{Guid.NewGuid():N}";

        var key = $"{prefix}:key";
        byte[] value = [1, 2, 3];
        await cache.SetAsync(key, value, TimeSpan.FromMinutes(1), token);
        Assert.True((await cache.GetAsync(key, token))?.SequenceEqual(value) == true);

        var getAndDeleteResults = await Task.WhenAll(Enumerable.Range(0, 16)
            .Select(_ => Task.Run(() => cache.GetAndDeleteAsync(key, token))));
        Assert.Equal(1, getAndDeleteResults.Count(result => result is not null));
        Assert.Null(await cache.GetAndDeleteAsync(key, token));

        await cache.RemoveAsync(key, token);
        Assert.Null(await cache.GetAsync(key, token));

        var lockKey = $"{prefix}:lock";
        byte[] owner = [1, 2, 3];
        byte[] other = [4, 5, 6];
        Assert.True(await cache.TryAddAsync(lockKey, owner, TimeSpan.FromMinutes(1), token));
        Assert.False(await cache.TryAddAsync(lockKey, other, TimeSpan.FromMinutes(1), token));
        Assert.False(await cache.RefreshIfEqualAsync(lockKey, other, TimeSpan.FromMinutes(1), token));
        Assert.True(await cache.RefreshIfEqualAsync(lockKey, owner, TimeSpan.FromMinutes(1), token));
        Assert.False(await cache.RemoveIfEqualAsync(lockKey, other, token));
        Assert.True(await cache.RemoveIfEqualAsync(lockKey, owner, token));
        Assert.True(await cache.TryAddAsync(lockKey, other, TimeSpan.FromMinutes(1), token));

        var counterKey = $"{prefix}:counter";
        Assert.Null(await cache.GetCounterAsync(counterKey, token));
        Assert.False(await cache.TryIncrementCounterAsync(counterKey, 1, TimeSpan.FromMinutes(1), token));
        Assert.Null(await cache.TryDecrementCounterAsync(counterKey, TimeSpan.FromMinutes(1),
            TimeSpan.FromMinutes(1), token));

        await cache.SetCounterAsync(counterKey, 0, TimeSpan.FromMinutes(1), token);
        var incrementResults = await Task.WhenAll(Enumerable.Range(0, 32).Select(_ => Task.Run(() =>
            cache.TryIncrementCounterAsync(counterKey, 8, TimeSpan.FromMinutes(1), token))));
        Assert.Equal(8, incrementResults.Count(result => result));
        Assert.Equal(8, await cache.GetCounterAsync(counterKey, token));

        var decrementResults = await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => Task.Run(() =>
            cache.TryDecrementCounterAsync(counterKey, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1),
                token))));
        Assert.Equal(8, decrementResults.Count(result => result is not null));
        Assert.Equal(0, await cache.GetCounterAsync(counterKey, token));
    }
}
