using System.Globalization;
using System.Text;
using Microsoft.Extensions.Caching.Memory;

namespace GZCTF.Services.Cache;

public sealed class MemoryAtomicCache(IMemoryCache memoryCache) : IAtomicCache
{
    private readonly Lock _gate = new();

    public Task<byte[]?> GetAsync(string key, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        lock (_gate)
            return Task.FromResult(GetValue(key));
    }

    public Task SetAsync(string key, byte[] value, TimeSpan expiry, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        lock (_gate)
            SetValue(key, value, expiry);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        lock (_gate)
            memoryCache.Remove(Key(key));
        return Task.CompletedTask;
    }

    public Task<byte[]?> GetAndDeleteAsync(string key, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var value = GetValue(key);
            if (value is not null)
                memoryCache.Remove(Key(key));
            return Task.FromResult(value);
        }
    }

    public Task<bool> TryAddAsync(string key, byte[] value, TimeSpan expiry, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (GetValue(key) is not null)
                return Task.FromResult(false);

            SetValue(key, value, expiry);
            return Task.FromResult(true);
        }
    }

    public Task<bool> RemoveIfEqualAsync(string key, byte[] value, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var current = GetValue(key);
            if (current is null || !current.AsSpan().SequenceEqual(value.AsSpan()))
                return Task.FromResult(false);

            memoryCache.Remove(Key(key));
            return Task.FromResult(true);
        }
    }

    public Task<bool> RefreshIfEqualAsync(string key, byte[] value, TimeSpan expiry,
        CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var current = GetValue(key);
            if (current is null || !current.AsSpan().SequenceEqual(value.AsSpan()))
                return Task.FromResult(false);

            SetValue(key, current, expiry);
            return Task.FromResult(true);
        }
    }

    public Task<int?> GetCounterAsync(string key, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        lock (_gate)
            return Task.FromResult(ParseCounter(GetValue(key)));
    }

    public Task SetCounterAsync(string key, int value, TimeSpan expiry, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        lock (_gate)
            SetValue(key, EncodeCounter(value), expiry);
        return Task.CompletedTask;
    }

    public Task<bool> TryIncrementCounterAsync(string key, int limit, TimeSpan expiry,
        CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (ParseCounter(GetValue(key)) is not { } count || count < 0 || count >= limit)
                return Task.FromResult(false);

            SetValue(key, EncodeCounter(count + 1), expiry);
            return Task.FromResult(true);
        }
    }

    public Task<int?> TryDecrementCounterAsync(string key, TimeSpan expiry, TimeSpan zeroExpiry,
        CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (ParseCounter(GetValue(key)) is not { } count || count <= 0)
                return Task.FromResult<int?>(null);

            var next = count - 1;
            SetValue(key, EncodeCounter(next), next == 0 ? zeroExpiry : expiry);
            return Task.FromResult<int?>(next);
        }
    }

    private byte[]? GetValue(string key)
    {
        if (!memoryCache.TryGetValue<byte[]>(Key(key), out var value) || value is null)
            return null;
        return value.ToArray();
    }

    private void SetValue(string key, byte[] value, TimeSpan expiry)
    {
        if (expiry <= TimeSpan.Zero)
        {
            memoryCache.Remove(Key(key));
            return;
        }

        memoryCache.Set(Key(key), value.ToArray(), new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = expiry
        });
    }

    private static string Key(string key) => CacheKey.KeyPrefix + key;

    private static byte[] EncodeCounter(int value) =>
        Encoding.ASCII.GetBytes(value.ToString(CultureInfo.InvariantCulture));

    private static int? ParseCounter(byte[]? value) =>
        value is not null &&
        int.TryParse(Encoding.ASCII.GetString(value), NumberStyles.Integer, CultureInfo.InvariantCulture,
            out var count)
            ? count
            : null;
}
