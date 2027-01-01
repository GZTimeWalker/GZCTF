using System.Threading.Tasks;
using GZCTF.Repositories;
using Xunit;

namespace GZCTF.Test.UnitTests.Repositories;

public class UserSearchRepositoryTests
{
    [Theory]
    [InlineData(@"a\b%c_d", @"a\\b\%c\_d")]
    [InlineData("plain", "plain")]
    [InlineData("%_\\", @"\%\_\\")]
    public void EscapeLike_EscapesWildcardsAndEscapeCharacter(string input, string expected) =>
        Assert.Equal(expected, UserSearchRepository.EscapeLike(input));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \t ")]
    public async Task SearchAsync_EmptyHint_ReturnsEmpty(string? hint)
    {
        var repository = new UserSearchRepository(null!, null!);

        var results = await repository.SearchAsync(hint, TestContext.Current.CancellationToken);

        Assert.Empty(results);
    }

    [Fact]
    public async Task SearchAsync_HintWithNulByte_ReturnsEmpty()
    {
        var repository = new UserSearchRepository(null!, null!);

        var results = await repository.SearchAsync("  full\0hint  ", TestContext.Current.CancellationToken);

        Assert.Empty(results);
    }
}
