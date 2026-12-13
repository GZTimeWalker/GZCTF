using System.Globalization;
using StackExchange.Redis;

namespace GZCTF.Services.Cache;

public sealed class RedisAtomicCache(IConnectionMultiplexer redis) : IAtomicCache
{
    public async Task<byte[]?> GetAsync(string key, CancellationToken token = default)
    {
        var value = await redis.GetDatabase().StringGetAsync(Key(key)).WaitAsync(token);
        return value.HasValue ? (byte[]?)value : null;
    }

    public async Task SetAsync(string key, byte[] value, TimeSpan expiry, CancellationToken token = default)
    {
        await redis.GetDatabase().StringSetAsync(Key(key), value, expiry).WaitAsync(token);
    }

    public async Task RemoveAsync(string key, CancellationToken token = default)
    {
        await redis.GetDatabase().KeyDeleteAsync(Key(key)).WaitAsync(token);
    }

    public async Task<byte[]?> GetAndDeleteAsync(string key, CancellationToken token = default)
    {
        var value = await redis.GetDatabase().StringGetDeleteAsync(Key(key)).WaitAsync(token);
        return value.HasValue ? (byte[]?)value : null;
    }

    public async Task<bool> TryAddAsync(string key, byte[] value, TimeSpan expiry, CancellationToken token = default)
    {
        return await redis.GetDatabase()
            .StringSetAsync(Key(key), value, expiry, When.NotExists)
            .WaitAsync(token);
    }

    public async Task<bool> RemoveIfEqualAsync(string key, byte[] value, CancellationToken token = default)
    {
        var database = redis.GetDatabase();
        var redisKey = Key(key);
        var transaction = database.CreateTransaction();
        transaction.AddCondition(Condition.StringEqual(redisKey, (RedisValue)value));
        _ = transaction.KeyDeleteAsync(redisKey);
        return await transaction.ExecuteAsync().WaitAsync(token);
    }

    public async Task<bool> RefreshIfEqualAsync(string key, byte[] value, TimeSpan expiry,
        CancellationToken token = default)
    {
        var database = redis.GetDatabase();
        var redisKey = Key(key);
        var transaction = database.CreateTransaction();
        transaction.AddCondition(Condition.StringEqual(redisKey, (RedisValue)value));
        _ = transaction.KeyExpireAsync(redisKey, expiry);
        return await transaction.ExecuteAsync().WaitAsync(token);
    }

    public async Task<int?> GetCounterAsync(string key, CancellationToken token = default)
    {
        var value = await redis.GetDatabase().StringGetAsync(Key(key)).WaitAsync(token);
        return ParseCounter(value);
    }

    public async Task SetCounterAsync(string key, int value, TimeSpan expiry, CancellationToken token = default)
    {
        await redis.GetDatabase()
            .StringSetAsync(Key(key), value.ToString(CultureInfo.InvariantCulture), expiry)
            .WaitAsync(token);
    }

    public async Task<bool> TryIncrementCounterAsync(string key, int limit, TimeSpan expiry,
        CancellationToken token = default)
    {
        var database = redis.GetDatabase();
        var redisKey = Key(key);

        while (true)
        {
            var value = await database.StringGetAsync(redisKey).WaitAsync(token);
            if (ParseCounter(value) is not { } count || count < 0 || count >= limit)
                return false;

            var transaction = database.CreateTransaction();
            transaction.AddCondition(Condition.StringEqual(redisKey, value));
            _ = transaction.StringSetAsync(redisKey, count + 1, expiry);
            if (await transaction.ExecuteAsync().WaitAsync(token))
                return true;
        }
    }

    public async Task<int?> TryDecrementCounterAsync(string key, TimeSpan expiry, TimeSpan zeroExpiry,
        CancellationToken token = default)
    {
        var database = redis.GetDatabase();
        var redisKey = Key(key);

        while (true)
        {
            var value = await database.StringGetAsync(redisKey).WaitAsync(token);
            if (ParseCounter(value) is not { } count || count <= 0)
                return null;

            var next = count - 1;
            var transaction = database.CreateTransaction();
            transaction.AddCondition(Condition.StringEqual(redisKey, value));
            _ = transaction.StringSetAsync(redisKey, next, next == 0 ? zeroExpiry : expiry);
            if (await transaction.ExecuteAsync().WaitAsync(token))
                return next;
        }
    }

    private static string Key(string key) => CacheKey.KeyPrefix + key;

    private static int? ParseCounter(RedisValue value) =>
        value.HasValue &&
        int.TryParse(value.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var count)
            ? count
            : null;
}
