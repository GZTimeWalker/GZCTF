using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using GZCTF.Models.Internal;
using GZCTF.Models.Request.Account;
using GZCTF.Models.Request.Info;
using GZCTF.Services;
using MemoryPack;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace GZCTF.Test.UnitTests.Services.Captcha;

public class AliyunCaptchaTests
{
    [Fact]
    public void Acs3SignerMatchesOfficialVector()
    {
        var payloadHash = AliyunAcs3Signer.HashHex([]);
        Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", payloadHash);

        var headers = new Dictionary<string, string>
        {
            ["host"] = "ecs.cn-shanghai.aliyuncs.com",
            ["x-acs-action"] = "RunInstances",
            ["x-acs-content-sha256"] = payloadHash,
            ["x-acs-date"] = "2023-10-26T10:22:32Z",
            ["x-acs-signature-nonce"] = "3156853299f313e23d1673dc12e1703d",
            ["x-acs-version"] = "2014-05-26"
        };

        var authorization = AliyunAcs3Signer.Sign(
            "POST",
            "/",
            "ImageId=win2019_1809_x64_dtc_zh-cn_40G_alibase_20230811.vhd&RegionId=cn-shanghai",
            headers,
            [],
            "YourAccessKeyId",
            "YourAccessKeySecret");

        Assert.Equal(
            "ACS3-HMAC-SHA256 Credential=YourAccessKeyId," +
            "SignedHeaders=host;x-acs-action;x-acs-content-sha256;x-acs-date;x-acs-signature-nonce;x-acs-version," +
            "Signature=06563a9e1b43f5dfe96b81484da74bceab24a1d853912eee15083a6f0f3283c0",
            authorization);
    }

    [Fact]
    public void ClientInfoExposesAliyunClientParameters()
    {
        var config = CreateConfig();

        var info = new ClientCaptchaInfoModel(config);

        Assert.Equal(CaptchaProvider.Aliyun, info.Type);
        Assert.Equal("cn", info.Params["region"]);
        Assert.Equal("prefix", info.Params["prefix"]);
        Assert.Equal("scene", info.Params["sceneId"]);
    }

    [Fact]
    public void ClientInfoFallsBackToNoneWhenAliyunConfigIsIncomplete()
    {
        var config = CreateConfig();
        config.Aliyun.AccessKeySecret = null;

        var info = new ClientCaptchaInfoModel(config);

        Assert.Equal(CaptchaProvider.None, info.Type);
        Assert.Empty(info.Params);
    }

    [Fact]
    public void ClientInfoRoundTripsThroughMemoryPack()
    {
        var info = new ClientCaptchaInfoModel(CreateConfig());

        var restored = MemoryPackSerializer.Deserialize<ClientCaptchaInfoModel>(
            MemoryPackSerializer.Serialize(info));

        Assert.NotNull(restored);
        Assert.Equal(CaptchaProvider.Aliyun, restored!.Type);
        Assert.Equal("scene", restored.Params["sceneId"]);
    }

    [Fact]
    public async Task VerifyAsyncAcceptsValidChallenge()
    {
        string? body = null;
        string? authorization = null;
        var service = CreateService(async (request, _) =>
        {
            body = await request.Content!.ReadAsStringAsync();
            authorization = request.Headers.Authorization?.ToString();
            return JsonResponse(new
            {
                Success = true,
                Code = "Success",
                Result = new { VerifyResult = true, VerifyCode = "T001" }
            });
        });

        var result = await service.VerifyAsync(new LoginModel { Challenge = "verify-param" },
            new DefaultHttpContext(), TestContext.Current.CancellationToken);

        Assert.True(result);
        Assert.NotNull(body);
        Assert.Equal("CaptchaVerifyParam=verify-param&SceneId=scene", body);
        Assert.StartsWith(
            "ACS3-HMAC-SHA256 Credential=access-key-id," +
            "SignedHeaders=content-type;host;x-acs-action;x-acs-content-sha256;x-acs-date;" +
            "x-acs-signature-nonce;x-acs-version,Signature=",
            authorization);
    }

    [Fact]
    public async Task VerifyAsyncRejectsFailedVerificationRegardlessOfFailureMode()
    {
        var service = CreateService((_, _) => Task.FromResult(JsonResponse(new
        {
            Success = true,
            Code = "Success",
            Result = new { VerifyResult = false, VerifyCode = "F001" }
        })), CaptchaFailureMode.Allow);

        var result = await service.VerifyAsync(new LoginModel { Challenge = "verify-param" },
            new DefaultHttpContext(), TestContext.Current.CancellationToken);

        Assert.False(result);
    }

    [Fact]
    public async Task VerifyAsyncAppliesFailureModeOnServerErrors()
    {
        var denyService = CreateService(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)),
            CaptchaFailureMode.Deny);
        var allowService = CreateService(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)),
            CaptchaFailureMode.Allow);

        Assert.False(await denyService.VerifyAsync(new LoginModel { Challenge = "verify-param" },
            new DefaultHttpContext(), TestContext.Current.CancellationToken));
        Assert.True(await allowService.VerifyAsync(new LoginModel { Challenge = "verify-param" },
            new DefaultHttpContext(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task VerifyAsyncAppliesFailureModeOnTransportErrors()
    {
        var denyService = CreateService((_, _) => throw new HttpRequestException("unavailable"),
            CaptchaFailureMode.Deny);
        var allowService = CreateService((_, _) => throw new HttpRequestException("unavailable"),
            CaptchaFailureMode.Allow);

        Assert.False(await denyService.VerifyAsync(new LoginModel { Challenge = "verify-param" },
            new DefaultHttpContext(), TestContext.Current.CancellationToken));
        Assert.True(await allowService.VerifyAsync(new LoginModel { Challenge = "verify-param" },
            new DefaultHttpContext(), TestContext.Current.CancellationToken));
    }

    private static CaptchaConfig CreateConfig() => new()
    {
        Provider = CaptchaProvider.Aliyun,
        FailureMode = CaptchaFailureMode.Deny,
        Aliyun = new AliyunCaptchaConfig
        {
            Region = "cn",
            Prefix = "prefix",
            SceneId = "scene",
            AccessKeyId = "access-key-id",
            AccessKeySecret = "access-key-secret"
        }
    };

    private static AliyunCaptcha CreateService(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder,
        CaptchaFailureMode failureMode = CaptchaFailureMode.Deny)
    {
        var config = CreateConfig();
        config.FailureMode = failureMode;
        return CreateService(config, responder);
    }

    private static AliyunCaptcha CreateService(
        CaptchaConfig config,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
    {
        return new AliyunCaptcha(
            Options.Create(config),
            NullLogger<AliyunCaptcha>.Instance,
            new HttpClient(new StubHandler(responder)));
    }

    private static HttpResponseMessage JsonResponse(object body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
    };

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken) => responder(request, cancellationToken);
    }
}
