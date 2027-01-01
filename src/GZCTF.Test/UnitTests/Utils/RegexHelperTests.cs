using System;
using System.Linq;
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
}
