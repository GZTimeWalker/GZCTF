using System;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using GZCTF.Models.Internal;
using GZCTF.Models.Request.Account;
using GZCTF.Services;
using GZCTF.Services.Cache;
using GZCTF.Utils;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Xunit;

namespace GZCTF.Test.UnitTests.Services.Captcha;

public class HashPowTests
{
    [Fact]
    public async Task VerifyAsyncAcceptsValidSolutionAndConsumesChallenge()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var cache = new MemoryAtomicCache(memory);
        var service = CreateService(cache);
        var id = RandomNumberGenerator.GetHexString(12, true);
        var challenge = RandomNumberGenerator.GetBytes(8);
        await cache.SetAsync(CacheKey.HashPow(id), challenge, TimeSpan.FromMinutes(5),
            TestContext.Current.CancellationToken);

        var token = $"{id}:{Convert.ToHexStringLower(Solve(challenge))}";

        Assert.True(await VerifyAsync(service, token));
        Assert.False(await VerifyAsync(service, token));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123456789012")]
    [InlineData("123456789012:")]
    [InlineData("12345678901:0011223344556677")]
    [InlineData("12345678901g:0011223344556677")]
    [InlineData("123456789012:001122334455667")]
    [InlineData("123456789012:00112233445566778")]
    [InlineData("123456789012:zzzzzzzzzzzzzzzz")]
    [InlineData("123456789012:0011223344556677:extra")]
    public async Task VerifyAsyncRejectsMalformedChallengeWithoutThrowing(string? challenge)
    {
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(new MemoryAtomicCache(memory));

        Assert.False(await VerifyAsync(service, challenge));
    }

    [Fact]
    public async Task VerifyAsyncRejectsOversizedChallengeWithoutThrowing()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(new MemoryAtomicCache(memory));

        Assert.False(await VerifyAsync(service, new string('a', 1_000_000)));
    }

    [Fact]
    public async Task VerifyAsyncConsumesChallengeOnFailedAttempt()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var cache = new MemoryAtomicCache(memory);
        var service = CreateService(cache);
        var token = TestContext.Current.CancellationToken;
        var id = RandomNumberGenerator.GetHexString(12, true);
        var challenge = RandomNumberGenerator.GetBytes(8);
        await cache.SetAsync(CacheKey.HashPow(id), challenge, TimeSpan.FromMinutes(5),
            token);
        var valid = $"{id}:{Convert.ToHexStringLower(Solve(challenge))}";

        Assert.False(await VerifyAsync(service, $"{id}:{Convert.ToHexStringLower(WrongAnswer(challenge))}"));
        Assert.False(await VerifyAsync(service, valid));
    }

    [Fact]
    public async Task VerifyAsyncAllowsSingleConsumer()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var cache = new MemoryAtomicCache(memory);
        var service = CreateService(cache);
        var token = TestContext.Current.CancellationToken;
        var id = RandomNumberGenerator.GetHexString(12, true);
        var challenge = RandomNumberGenerator.GetBytes(8);
        await cache.SetAsync(CacheKey.HashPow(id), challenge, TimeSpan.FromMinutes(5), token);
        var proof = $"{id}:{Convert.ToHexStringLower(Solve(challenge))}";

        var results = await Task.WhenAll(Enumerable.Range(0, 32)
            .Select(_ => Task.Run(() => VerifyAsync(service, proof))));

        Assert.Equal(1, results.Count(success => success));
    }

    [Fact]
    public async Task MemoryAtomicCacheAllowsSingleGetAndDelete()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var cache = new MemoryAtomicCache(memory);
        var token = TestContext.Current.CancellationToken;
        await cache.SetAsync("key", [1, 2, 3], TimeSpan.FromMinutes(1), token);

        var results = await Task.WhenAll(Enumerable.Range(0, 32)
            .Select(_ => Task.Run(() => cache.GetAndDeleteAsync("key", token))));

        Assert.Single(results, value => value is not null);
        Assert.Null(await cache.GetAndDeleteAsync("key", token));
    }

    [Fact]
    public async Task MemoryAtomicCacheIncrementRespectsLimit()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var cache = new MemoryAtomicCache(memory);
        var token = TestContext.Current.CancellationToken;
        await cache.SetCounterAsync("counter", 0, TimeSpan.FromMinutes(1), token);

        var results = await Task.WhenAll(Enumerable.Range(0, 64)
            .Select(_ => Task.Run(() =>
                cache.TryIncrementCounterAsync("counter", 16, TimeSpan.FromMinutes(1), token))));

        Assert.Equal(16, results.Count(success => success));
        Assert.Equal(16, await cache.GetCounterAsync("counter", token));
    }

    [Fact]
    public async Task MemoryAtomicCacheDecrementStopsAtZero()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var cache = new MemoryAtomicCache(memory);
        var token = TestContext.Current.CancellationToken;
        await cache.SetCounterAsync("counter", 5, TimeSpan.FromMinutes(1), token);

        var results = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => Task.Run(() => cache.TryDecrementCounterAsync("counter",
                TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1), token))));

        Assert.Equal(5, results.Count(value => value is not null));
        Assert.Equal(0, await cache.GetCounterAsync("counter", token));
    }

    [Fact]
    public async Task MemoryAtomicCacheLockOperationsCheckOwner()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var cache = new MemoryAtomicCache(memory);
        var token = TestContext.Current.CancellationToken;
        byte[] owner = [1, 2, 3];
        byte[] other = [4, 5, 6];

        Assert.True(await cache.TryAddAsync("lock", owner, TimeSpan.FromMinutes(1), token));
        Assert.False(await cache.TryAddAsync("lock", other, TimeSpan.FromMinutes(1), token));
        Assert.False(await cache.RefreshIfEqualAsync("lock", other, TimeSpan.FromMinutes(1), token));
        Assert.True(await cache.RefreshIfEqualAsync("lock", owner, TimeSpan.FromMinutes(1), token));
        Assert.False(await cache.RemoveIfEqualAsync("lock", other, token));
        Assert.True(await cache.RemoveIfEqualAsync("lock", owner, token));
        Assert.True(await cache.TryAddAsync("lock", other, TimeSpan.FromMinutes(1), token));
    }

    private static HashPow CreateService(IAtomicCache cache) =>
        new(Options.Create(new CaptchaConfig
        {
            Provider = CaptchaProvider.HashPow,
            HashPow = new HashPowConfig { Difficulty = 8 }
        }), cache);

    private static Task<bool> VerifyAsync(HashPow service, string? challenge) =>
        service.VerifyAsync(new LoginModel { Challenge = challenge },
            new DefaultHttpContext(), TestContext.Current.CancellationToken);

    private static byte[] Solve(byte[] challenge)
    {
        var answer = new byte[8];
        var buffer = new byte[challenge.Length + answer.Length];
        challenge.CopyTo(buffer, 0);

        for (uint nonce = 0; ; nonce++)
        {
            buffer[^4] = (byte)(nonce >> 24);
            buffer[^3] = (byte)(nonce >> 16);
            buffer[^2] = (byte)(nonce >> 8);
            buffer[^1] = (byte)nonce;
            if (SHA256.HashData(buffer).LeadingZeros() < 8)
                continue;

            answer[^4] = buffer[^4];
            answer[^3] = buffer[^3];
            answer[^2] = buffer[^2];
            answer[^1] = buffer[^1];
            return answer;
        }
    }

    private static byte[] WrongAnswer(byte[] challenge)
    {
        var answer = new byte[8];
        var buffer = new byte[challenge.Length + answer.Length];
        challenge.CopyTo(buffer, 0);

        for (uint nonce = 0; ; nonce++)
        {
            buffer[^4] = (byte)(nonce >> 24);
            buffer[^3] = (byte)(nonce >> 16);
            buffer[^2] = (byte)(nonce >> 8);
            buffer[^1] = (byte)nonce;
            if (SHA256.HashData(buffer).LeadingZeros() >= 8)
                continue;

            answer[^4] = buffer[^4];
            answer[^3] = buffer[^3];
            answer[^2] = buffer[^2];
            answer[^1] = buffer[^1];
            return answer;
        }
    }
}
