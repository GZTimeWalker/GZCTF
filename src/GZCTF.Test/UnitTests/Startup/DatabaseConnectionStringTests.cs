using GZCTF.Extensions.Startup;
using Npgsql;
using Xunit;

namespace GZCTF.Test.UnitTests.Startup;

public class DatabaseConnectionStringTests
{
    [Fact]
    public void GssEncryptionDisabledWhenNotConfigured()
    {
        var result = DatabaseExtension.DisableGssEncryptionUnlessConfigured(
            "Host=postgres;Port=5432;Database=gzctf;Username=gzctf;Password=secret");
        var builder = new NpgsqlConnectionStringBuilder(result);

        Assert.Equal(GssEncryptionMode.Disable, builder.GssEncryptionMode);
        Assert.Equal("postgres", builder.Host);
        Assert.Equal(5432, builder.Port);
        Assert.Equal("gzctf", builder.Database);
        Assert.Equal("gzctf", builder.Username);
        Assert.Equal("secret", builder.Password);
    }

    [Theory]
    [InlineData("GSS Encryption Mode=Prefer", GssEncryptionMode.Prefer)]
    [InlineData("GSS Encryption Mode=Require", GssEncryptionMode.Require)]
    [InlineData("GssEncryptionMode=Prefer", GssEncryptionMode.Prefer)]
    [InlineData("gss encryption mode=Disable", GssEncryptionMode.Disable)]
    public void ExplicitGssEncryptionModeIsPreserved(string option, GssEncryptionMode expected)
    {
        var result = DatabaseExtension.DisableGssEncryptionUnlessConfigured(
            $"Host=postgres;Database=gzctf;Username=gzctf;Password=secret;{option}");
        var builder = new NpgsqlConnectionStringBuilder(result);

        Assert.Equal(expected, builder.GssEncryptionMode);
        Assert.Equal("postgres", builder.Host);
        Assert.Equal("gzctf", builder.Database);
    }
}
