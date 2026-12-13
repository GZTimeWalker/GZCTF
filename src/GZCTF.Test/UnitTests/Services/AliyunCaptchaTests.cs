using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AlibabaCloud.SDK.Captcha20230305.Models;
using GZCTF.Extensions;
using GZCTF.Models.Internal;
using GZCTF.Models.Request.Account;
using GZCTF.Models.Request.Info;
using GZCTF.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace GZCTF.Test.UnitTests.Services;

public sealed class AliyunCaptchaTests
{
    private static ConfigurationManager Configuration() => new()
    {
        ["CaptchaConfig:Provider"] = "Aliyun",
        ["CaptchaConfig:Aliyun:Region"] = "sgp",
        ["CaptchaConfig:Aliyun:Prefix"] = "example",
        ["CaptchaConfig:Aliyun:SceneId"] = "account",
        ["CaptchaConfig:Aliyun:AccessKeyId"] = "test-id",
        ["CaptchaConfig:Aliyun:AccessKeySecret"] = "test-secret"
    };

    [Fact]
    public void ClientInfo_ExposesWidgetSettingsButNotCredentials()
    {
        using var services = new ServiceCollection().AddLogging().AddCaptchaService(Configuration()).BuildServiceProvider();
        var info = services.GetRequiredService<ICaptchaService>().ClientInfo();
        Assert.Equal(new AliyunCaptchaInfo("sgp", "example", "account"), info.Aliyun);
        var json = JsonSerializer.Serialize(info);
        Assert.DoesNotContain("test-id", json);
        Assert.DoesNotContain("test-secret", json);

        var policy = HandlerExtension.GetContentSecurityPolicy("nonce", true);
        Assert.Contains("https://o.alicdn.com", policy);
        Assert.Contains("https://*.captcha-open-sgp.aliyuncs.com", policy);
        Assert.DoesNotContain("https://*.aliyuncs.com", policy);
        Assert.DoesNotContain("aliyuncs.com", HandlerExtension.GetContentSecurityPolicy("nonce", false));
    }

    [Theory]
    [InlineData("Region", "unknown")]
    [InlineData("Prefix", "")]
    [InlineData("SceneId", "")]
    [InlineData("AccessKeyId", "")]
    [InlineData("AccessKeySecret", "")]
    public void InvalidSettings_AreRejected(string field, string value)
    {
        var config = Configuration();
        config[$"CaptchaConfig:Aliyun:{field}"] = value;
        using var services = new ServiceCollection().AddLogging().AddCaptchaService(config).BuildServiceProvider();
        Assert.Throws<OptionsValidationException>(() => services.GetRequiredService<ICaptchaService>());
    }

    [Theory]
    [InlineData(200, true, true, true)]
    [InlineData(200, true, false, false)]
    [InlineData(200, true, null, false)]
    [InlineData(200, false, true, false)]
    [InlineData(503, true, true, false)]
    public async Task VerifyAsync_RequiresSuccessfulCallAndPositiveVerdict(int status, bool success,
        bool? verified, bool expected)
    {
        var config = Configuration().GetSection("CaptchaConfig").Get<CaptchaConfig>()!;
        var model = new LoginModel { Challenge = "opaque+/value==" };
        var calls = 0;
        var captcha = new AliyunCaptcha(Options.Create(config), NullLogger<AliyunCaptcha>.Instance, (request, runtime) =>
        {
            calls++;
            Assert.Equal("account", request.SceneId);
            Assert.Equal(model.Challenge, request.CaptchaVerifyParam);
            Assert.False(runtime.Autoretry);
            return Task.FromResult(new VerifyIntelligentCaptchaResponse
            {
                StatusCode = status,
                Body = new() { Success = success, Result = verified.HasValue ? new() { VerifyResult = verified } : null }
            });
        });

        Assert.Equal(expected, await captcha.VerifyAsync(model, new DefaultHttpContext(), TestContext.Current.CancellationToken));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task VerifyAsync_RejectsMissingTokensAndOutagesButPropagatesCancellation()
    {
        var config = Configuration().GetSection("CaptchaConfig").Get<CaptchaConfig>()!;
        var calls = 0;
        var captcha = new AliyunCaptcha(Options.Create(config), NullLogger<AliyunCaptcha>.Instance, (_, _) =>
        {
            calls++;
            throw new HttpRequestException();
        });
        var context = new DefaultHttpContext();
        var model = new LoginModel();
        Assert.False(await captcha.VerifyAsync(model, context, TestContext.Current.CancellationToken));
        Assert.Equal(0, calls);
        model.Challenge = "opaque";
        Assert.False(await captcha.VerifyAsync(model, context, TestContext.Current.CancellationToken));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            captcha.VerifyAsync(model, context, new CancellationToken(true)));
        Assert.Equal(1, calls);
    }
}
