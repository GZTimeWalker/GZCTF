using System.Net;
using System.Security.Cryptography;
using AlibabaCloud.SDK.Captcha20230305.Models;
using AlibabaCloud.TeaUtil.Models;
using GZCTF.Models.Internal;
using GZCTF.Models.Request.Info;
using GZCTF.Services.Cache;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;
using Tea;
using AliyunClient = AlibabaCloud.SDK.Captcha20230305.Client;

namespace GZCTF.Services;

public interface ICaptchaService
{
    /// <summary>
    /// Verify the captcha response
    /// </summary>
    /// <param name="model">Captcha model</param>
    /// <param name="context">HttpContext</param>
    /// <param name="token"></param>
    /// <returns>Whether the captcha is valid</returns>
    Task<bool> VerifyAsync(ModelWithCaptcha model, HttpContext context, CancellationToken token = default);

    /// <summary>
    /// Get client captcha configuration
    /// </summary>
    /// <returns>Client configuration</returns>
    ClientCaptchaInfoModel ClientInfo();
}

public abstract class ModelWithCaptcha
{
    /// <summary>
    /// Captcha Challenge
    /// </summary>
    public string? Challenge { get; set; }
}

public class CaptchaServiceBase(IOptions<CaptchaConfig>? options) : ICaptchaService
{
    protected readonly CaptchaConfig? Config = options?.Value;

    public ClientCaptchaInfoModel ClientInfo() => new(Config);

    public virtual Task<bool> VerifyAsync(ModelWithCaptcha model, HttpContext context,
        CancellationToken token = default) =>
        Task.FromResult(true);
}

public sealed class CloudflareTurnstile(IOptions<CaptchaConfig>? options) : CaptchaServiceBase(options)
{
    private readonly HttpClient _httpClient = new();

    public override async Task<bool> VerifyAsync(ModelWithCaptcha model, HttpContext context,
        CancellationToken token = default)
    {
        if (Config is null || string.IsNullOrWhiteSpace(Config.SecretKey))
            return true;

        if (string.IsNullOrEmpty(model.Challenge) || context.Connection.RemoteIpAddress is null)
            return false;

        var ip = context.Connection.RemoteIpAddress;

        TurnstileRequestModel req = new()
        {
            Secret = Config.SecretKey,
            Response = model.Challenge,
            RemoteIp = ip.ToString()
        };

        const string api = "https://challenges.cloudflare.com/turnstile/v0/siteverify";

        var result = await _httpClient.PostAsJsonAsync(api, req, token);
        var res = await result.Content.ReadFromJsonAsync<TurnstileResponseModel>(token);

        return res is not null && res.Success;
    }
}

public sealed class AliyunCaptcha : CaptchaServiceBase
{
    private readonly ILogger<AliyunCaptcha> _logger;
    private readonly Func<VerifyIntelligentCaptchaRequest, RuntimeOptions, Task<VerifyIntelligentCaptchaResponse>> _verify;

    public AliyunCaptcha(IOptions<CaptchaConfig> options, ILogger<AliyunCaptcha> logger)
        : this(options, logger, CreateClient(options.Value.Aliyun).VerifyIntelligentCaptchaWithOptionsAsync) { }

    internal AliyunCaptcha(IOptions<CaptchaConfig> options, ILogger<AliyunCaptcha> logger,
        Func<VerifyIntelligentCaptchaRequest, RuntimeOptions, Task<VerifyIntelligentCaptchaResponse>> verify)
        : base(options)
    {
        _logger = logger;
        _verify = verify;
    }

    private static AliyunClient CreateClient(AliyunCaptchaConfig config) => new(new()
    {
        AccessKeyId = config.AccessKeyId,
        AccessKeySecret = config.AccessKeySecret,
        RegionId = config.RegionId,
        Endpoint = $"captcha.{config.RegionId}.aliyuncs.com"
    });

    public override async Task<bool> VerifyAsync(ModelWithCaptcha model, HttpContext context,
        CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(model.Challenge) || Config?.Aliyun is not { Valid: true } config)
            return false;

        token.ThrowIfCancellationRequested();
        var request = new VerifyIntelligentCaptchaRequest
        {
            SceneId = config.SceneId,
            CaptchaVerifyParam = model.Challenge
        };
        // Verification parameters are single-use.
        var runtime = new RuntimeOptions { Autoretry = false, ConnectTimeout = 2000, ReadTimeout = 3000 };
        try
        {
            var response = await _verify(request, runtime).WaitAsync(token);
            return response is { StatusCode: 200, Body: { Success: true, Result.VerifyResult: true } };
        }
        catch (Exception ex) when (ex is TeaException or TeaUnretryableException or TeaRetryableException
                                       or HttpRequestException or WebException or Newtonsoft.Json.JsonException ||
                                   ex is OperationCanceledException && !token.IsCancellationRequested)
        {
            _logger.LogWarning("Aliyun CAPTCHA verification failed: {ErrorType}", ex.GetType().Name);
            return false;
        }
    }
}

public sealed class HashPow(IOptions<CaptchaConfig>? options, IDistributedCache cache) :
    CaptchaServiceBase(options)
{
    private const int AnswerLength = 8;

    public override async Task<bool> VerifyAsync(ModelWithCaptcha model, HttpContext context,
        CancellationToken token = default)
    {
        if (Config is null)
            return true;

        if (string.IsNullOrWhiteSpace(model.Challenge))
            return false;

        var parts = model.Challenge.Split(':');
        if (parts.Length != 2)
            return false;

        var id = parts[0];
        var ans = parts[1];
        if (ans.Length != AnswerLength * 2)
            return false;

        var key = CacheKey.HashPow(id);
        var challenge = await cache.GetAsync(key, token);
        if (challenge is null)
            return false;

        Span<byte> span = stackalloc byte[challenge.Length + AnswerLength];
        challenge.CopyTo(span);
        Convert.FromHexString(ans).CopyTo(span[challenge.Length..]);

        var leadingZeros = SHA256.HashData(span).LeadingZeros();

        var result = leadingZeros >= Config.HashPow.Difficulty;
        if (result)
            await cache.RemoveAsync(key, token);

        return result;
    }
}

public static class CaptchaServiceExtension
{
    extension(IServiceCollection services)
    {
        internal IServiceCollection AddCaptchaService(IConfiguration configuration)
        {
            var section = configuration.GetSection(nameof(CaptchaConfig));
            services.AddOptions<CaptchaConfig>().Bind(section)
                .Validate(c => c.Provider != CaptchaProvider.Aliyun || c.Aliyun.Valid,
                    "CaptchaConfig:Aliyun requires Region (cn or sgp), Prefix, SceneId, AccessKeyId and AccessKeySecret.")
                .ValidateOnStart();

            return section.GetValue<CaptchaProvider>(nameof(CaptchaConfig.Provider)) switch
            {
                CaptchaProvider.HashPow => services.AddSingleton<ICaptchaService, HashPow>(),
                CaptchaProvider.CloudflareTurnstile => services.AddSingleton<ICaptchaService, CloudflareTurnstile>(),
                CaptchaProvider.Aliyun => services.AddSingleton<ICaptchaService, AliyunCaptcha>(),
                _ => services.AddSingleton<ICaptchaService, CaptchaServiceBase>()
            };
        }
    }
}
