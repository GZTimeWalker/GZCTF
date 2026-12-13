using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using GZCTF.Extensions;
using GZCTF.Models.Request.Account;
using GZCTF.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace GZCTF.Test.UnitTests.Services;

public sealed class CapTests
{
    private static ServiceProvider ConfigureCap(string url, string? secret = "test-secret")
    {
        var configuration = new ConfigurationManager
        {
            ["CaptchaConfig:Provider"] = "Cap",
            ["CaptchaConfig:CapUrl"] = url,
            ["CaptchaConfig:SiteKey"] = "012345abcd",
            ["CaptchaConfig:SecretKey"] = secret
        };
        return new ServiceCollection().AddLogging().AddCaptchaService(configuration).BuildServiceProvider();
    }

    [Fact]
    public void ClientInfo_ExposesOnlyThePublicEndpoint_AndCspAllowsItsOrigin()
    {
        using var services = ConfigureCap("https://cap.example.org:8443/prefix/");
        var info = services.GetRequiredService<ICaptchaService>().ClientInfo();
        Assert.NotNull(info.CapEndpoint);
        Assert.Equal("https://cap.example.org:8443/prefix/012345abcd/", info.CapEndpoint);
        Assert.DoesNotContain("test-secret", JsonSerializer.Serialize(info));

        var policy = HandlerExtension.GetContentSecurityPolicy("nonce", new Uri(info.CapEndpoint));
        Assert.Contains("https://cap.example.org:8443;", policy);
        Assert.Contains("'wasm-unsafe-eval'", policy);
        Assert.Contains("worker-src 'self' blob:", policy);
        Assert.DoesNotContain("'unsafe-eval'", policy);
        Assert.DoesNotContain("'wasm-unsafe-eval'", HandlerExtension.GetContentSecurityPolicy("nonce", null));
    }

    [Theory]
    [InlineData("https://cap.example.org", null)]
    [InlineData("http://cap.example.org", "test-secret")]
    [InlineData("https://cap.example.org?private=value", "test-secret")]
    public void InvalidConfiguration_IsRejected(string url, string? secret)
    {
        using var services = ConfigureCap(url, secret);
        Assert.Throws<OptionsValidationException>(() => services.GetRequiredService<ICaptchaService>());
    }

    [Fact]
    public async Task VerifyAsync_AcceptsOnlySuccessfulVerification_AndFailsClosedDuringOutages()
    {
        var token = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var server = builder.Build();
        var requests = 0;
        server.MapPost("/prefix/012345abcd/siteverify", (JsonElement body) =>
        {
            requests++;
            if (body.GetProperty("secret").GetString() != "test-secret")
                return Results.StatusCode(StatusCodes.Status403Forbidden);

            return body.GetProperty("response").GetString() switch
            {
                "valid" => Results.Ok(new { success = true }),
                "malformed" => Results.Text("not JSON"),
                "unavailable" => Results.Json(new { success = true }, statusCode: 503),
                _ => Results.Ok(new { success = false })
            };
        });
        await server.StartAsync(token);

        using var services = ConfigureCap($"{server.Urls.Single()}/prefix");
        var captcha = services.GetRequiredService<ICaptchaService>();
        Task<bool> Verify(string? challenge) =>
            captcha.VerifyAsync(new LoginModel { Challenge = challenge }, new DefaultHttpContext(), token);

        Assert.False(await Verify(null));
        Assert.True(await Verify("valid"));
        Assert.False(await Verify("invalid"));
        Assert.False(await Verify("malformed"));
        Assert.False(await Verify("unavailable"));
        Assert.Equal(4, requests);

        await server.StopAsync(token);
        Assert.False(await Verify("valid"));
    }
}
