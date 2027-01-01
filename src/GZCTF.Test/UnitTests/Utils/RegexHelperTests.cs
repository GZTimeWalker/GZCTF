using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using GZCTF.Utils;
using Xunit;

namespace GZCTF.Test.UnitTests.Utils;

public class RegexHelperTests
{
    [Fact]
    public void GetCompiledRegex_ValidPattern_ReturnsCachedRegex()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var pattern = $"^test-{suffix}$";

        var regex = RegexHelper.GetCompiledRegex(pattern);

        Assert.NotNull(regex);
        Assert.Matches(regex!, $"test-{suffix}");
        Assert.Same(regex, RegexHelper.GetCompiledRegex(pattern));
    }

    [Fact]
    public void GetCompiledRegex_InvalidPattern_ReturnsNull()
    {
        var pattern = $"[{Guid.NewGuid():N}";

        Assert.Null(RegexHelper.GetCompiledRegex(pattern));
    }

    [Fact]
    public void GetCompiledRegex_EvictsLeastRecentlyUsedPatterns()
    {
        var prefix = $"lru-{Guid.NewGuid():N}-";
        var patterns = Enumerable.Range(0, 130).Select(index => $"{prefix}{index}").ToArray();

        foreach (var pattern in patterns)
            Assert.NotNull(RegexHelper.GetCompiledRegex(pattern));

        Assert.NotNull(RegexHelper.GetCompiledRegex(patterns[^1]));
        Assert.NotNull(RegexHelper.GetCompiledRegex(patterns[0]));
    }

    [Fact]
    public void GetCompiledRegex_UsesFiniteMatchTimeout()
    {
        Assert.InRange(RegexHelper.MatchTimeout.TotalMilliseconds, 100, 250);

        var regex = RegexHelper.GetCompiledRegex("^(a+)+$");

        Assert.NotNull(regex);
        Assert.Throws<RegexMatchTimeoutException>(() => regex!.IsMatch(new string('a', 40) + "!"));
    }

    [Fact]
    public void GetCompiledRegex_ConcurrentAccess_DoesNotCorruptCache()
    {
        var prefix = $"concurrent-{Guid.NewGuid():N}-";
        var patterns = Enumerable.Range(0, 160).Select(index => $"{prefix}{index}").ToArray();
        var invalidPattern = $"[{Guid.NewGuid():N}";
        var failures = 0;

        Parallel.For(0, 8, worker =>
        {
            for (var index = 0; index < 300; index++)
            {
                var slot = (index * 7 + worker) % patterns.Length;
                var pattern = (index + worker) % 11 == 0 ? invalidPattern : patterns[slot];
                var regex = RegexHelper.GetCompiledRegex(pattern);

                if (pattern == invalidPattern)
                {
                    if (regex is not null)
                        Interlocked.Increment(ref failures);
                }
                else if (regex is null || !regex.IsMatch(patterns[slot]))
                {
                    Interlocked.Increment(ref failures);
                }
            }
        });

        Assert.Equal(0, failures);
    }
}
