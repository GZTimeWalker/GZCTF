namespace GZCTF.Services.Cache;

/// <summary>
/// Cache operations whose compound steps are executed atomically by the backend.
/// </summary>
public interface IAtomicCache
{
    /// <summary>
    /// Get the value stored under the key.
    /// </summary>
    /// <param name="key">cache key</param>
    /// <param name="token">cancellation token</param>
    /// <returns>stored value, or null if the key does not exist or has expired</returns>
    Task<byte[]?> GetAsync(string key, CancellationToken token = default);

    /// <summary>
    /// Store the value under the key and reset its expiration.
    /// </summary>
    /// <param name="key">cache key</param>
    /// <param name="value">value to store</param>
    /// <param name="expiry">time to live</param>
    /// <param name="token">cancellation token</param>
    Task SetAsync(string key, byte[] value, TimeSpan expiry, CancellationToken token = default);

    /// <summary>
    /// Remove the key if it exists.
    /// </summary>
    /// <param name="key">cache key</param>
    /// <param name="token">cancellation token</param>
    Task RemoveAsync(string key, CancellationToken token = default);

    /// <summary>
    /// Read and remove the key in one atomic operation.
    /// </summary>
    /// <param name="key">cache key</param>
    /// <param name="token">cancellation token</param>
    /// <returns>removed value, or null if the key does not exist or has expired</returns>
    Task<byte[]?> GetAndDeleteAsync(string key, CancellationToken token = default);

    /// <summary>
    /// Store the value only if the key does not already exist.
    /// </summary>
    /// <param name="key">cache key</param>
    /// <param name="value">value to store</param>
    /// <param name="expiry">time to live</param>
    /// <param name="token">cancellation token</param>
    /// <returns>true if the value was stored, otherwise false</returns>
    Task<bool> TryAddAsync(string key, byte[] value, TimeSpan expiry, CancellationToken token = default);

    /// <summary>
    /// Remove the key only if its current value equals the expected value.
    /// </summary>
    /// <param name="key">cache key</param>
    /// <param name="value">expected current value</param>
    /// <param name="token">cancellation token</param>
    /// <returns>true if the key was removed, otherwise false</returns>
    Task<bool> RemoveIfEqualAsync(string key, byte[] value, CancellationToken token = default);

    /// <summary>
    /// Refresh the key expiration only if its current value equals the expected value.
    /// </summary>
    /// <param name="key">cache key</param>
    /// <param name="value">expected current value</param>
    /// <param name="expiry">time to live</param>
    /// <param name="token">cancellation token</param>
    /// <returns>true if the expiration was refreshed, otherwise false</returns>
    Task<bool> RefreshIfEqualAsync(string key, byte[] value, TimeSpan expiry, CancellationToken token = default);

    /// <summary>
    /// Get the integer counter stored under the key.
    /// </summary>
    /// <param name="key">cache key</param>
    /// <param name="token">cancellation token</param>
    /// <returns>counter value, or null if the key is missing or holds an invalid value</returns>
    Task<int?> GetCounterAsync(string key, CancellationToken token = default);

    /// <summary>
    /// Store the integer counter under the key and reset its expiration.
    /// </summary>
    /// <param name="key">cache key</param>
    /// <param name="value">counter value</param>
    /// <param name="expiry">time to live</param>
    /// <param name="token">cancellation token</param>
    Task SetCounterAsync(string key, int value, TimeSpan expiry, CancellationToken token = default);

    /// <summary>
    /// Increment the counter only if its current value is non-negative and less than the limit.
    /// </summary>
    /// <param name="key">cache key</param>
    /// <param name="limit">exclusive upper bound for the counter</param>
    /// <param name="expiry">time to live after the increment</param>
    /// <param name="token">cancellation token</param>
    /// <returns>true if the counter was incremented, otherwise false</returns>
    Task<bool> TryIncrementCounterAsync(string key, int limit, TimeSpan expiry,
        CancellationToken token = default);

    /// <summary>
    /// Decrement the counter only if its current value is positive.
    /// </summary>
    /// <param name="key">cache key</param>
    /// <param name="expiry">time to live when the counter remains positive</param>
    /// <param name="zeroExpiry">time to live when the counter reaches zero</param>
    /// <param name="token">cancellation token</param>
    /// <returns>new counter value, or null if the counter was missing, invalid, or not positive</returns>
    Task<int?> TryDecrementCounterAsync(string key, TimeSpan expiry, TimeSpan zeroExpiry,
        CancellationToken token = default);
}
