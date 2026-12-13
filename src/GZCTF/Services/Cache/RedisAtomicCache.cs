using StackExchange.Redis;

namespace GZCTF.Services.Cache;

public sealed class RedisAtomicCache(IConnectionMultiplexer redis) : IAtomicCache
{
    private const string LockPrefix = "lock:";
    private static readonly TimeSpan LockExpiry = TimeSpan.FromSeconds(2);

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
        await redis.GetDatabase().StringSetAsync(Key(key), value, expiry).WaitAsync(token);
    }

    public async Task<bool> TryIncrementCounterAsync(string key, int limit, TimeSpan expiry,
        CancellationToken token = default)
    {
        var database = redis.GetDatabase();
        var redisKey = Key(key);
        var lockKey = Key(LockPrefix + key);
        var lockValue = Guid.NewGuid().ToByteArray();
        if (!await AcquireLockAsync(database, lockKey, redisKey, lockValue,
                value => ParseCounter(value) is not { } count || count < 0 || count >= limit, token))
            return false;

        try
        {
            var value = await database.StringGetAsync(redisKey).WaitAsync(token);
            if (ParseCounter(value) is not { } count || count < 0 || count >= limit)
                return false;

            await database.StringSetAsync(redisKey, count + 1, expiry).WaitAsync(token);
            return true;
        }
        finally
        {
            await ReleaseLockAsync(database, lockKey, lockValue);
        }
    }

    public async Task<int?> TryDecrementCounterAsync(string key, TimeSpan expiry, TimeSpan zeroExpiry,
        CancellationToken token = default)
    {
        var database = redis.GetDatabase();
        var redisKey = Key(key);
        var lockKey = Key(LockPrefix + key);
        var lockValue = Guid.NewGuid().ToByteArray();
        if (!await AcquireLockAsync(database, lockKey, redisKey, lockValue,
                value => ParseCounter(value) is not { } count || count <= 0, token))
            return null;

        try
        {
            var value = await database.StringGetAsync(redisKey).WaitAsync(token);
            if (ParseCounter(value) is not { } count || count <= 0)
                return null;

            var next = count - 1;
            await database.StringSetAsync(redisKey, next, next == 0 ? zeroExpiry : expiry)
                .WaitAsync(token);
            return next;
        }
        finally
        {
            await ReleaseLockAsync(database, lockKey, lockValue);
        }
    }

    private static async Task<bool> AcquireLockAsync(IDatabase database, string lockKey, string redisKey,
        byte[] lockValue, Func<RedisValue, bool> shouldAbort, CancellationToken token)
    {
        while (true)
        {
            if (await database.StringSetAsync(lockKey, lockValue, LockExpiry, When.NotExists)
                    .WaitAsync(token))
                return true;

            var value = await database.StringGetAsync(redisKey).WaitAsync(token);
            if (shouldAbort(value))
                return false;

            await Task.Delay(Random.Shared.Next(1, 4), token);
        }
    }

    private static async Task ReleaseLockAsync(IDatabase database, string lockKey, byte[] lockValue)
    {
        var transaction = database.CreateTransaction();
        transaction.AddCondition(Condition.StringEqual(lockKey, (RedisValue)lockValue));
        _ = transaction.KeyDeleteAsync(lockKey);
        await transaction.ExecuteAsync();
    }

    private static string Key(string key) => CacheKey.KeyPrefix + key;

    private static int? ParseCounter(RedisValue value) =>
        value.HasValue && value.TryParse(out int count) ? count : null;
}
