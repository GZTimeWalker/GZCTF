using System.Security.Cryptography;
using GZCTF.Models.Internal;
using GZCTF.Models.Request.Info;
using GZCTF.Services.Cache;
using Microsoft.Extensions.Options;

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

public sealed class HashPow(IOptions<CaptchaConfig>? options, IAtomicCache cache) :
    CaptchaServiceBase(options)
{
    private const int IdLength = 12;
    private const int AnswerLength = 8;
    private const int ChallengeLength = IdLength + 1 + AnswerLength * 2;

    public override async Task<bool> VerifyAsync(ModelWithCaptcha model, HttpContext context,
        CancellationToken token = default)
    {
        if (Config is null)
            return true;

        if (string.IsNullOrWhiteSpace(model.Challenge) || model.Challenge.Length != ChallengeLength)
            return false;

        var separator = model.Challenge[IdLength];
        if (separator != ':')
            return false;

        var id = model.Challenge[..IdLength];
        foreach (var c in id)
            if (!char.IsAsciiHexDigit(c))
                return false;

        var ans = model.Challenge[(IdLength + 1)..];
        var answer = new byte[AnswerLength];
        for (var i = 0; i < AnswerLength; i++)
        {
            var high = HexValue(ans[i * 2]);
            var low = HexValue(ans[i * 2 + 1]);
            if (high < 0 || low < 0)
                return false;
            answer[i] = (byte)((high << 4) | low);
        }

        var key = CacheKey.HashPow(id);
        var challenge = await cache.GetAndDeleteAsync(key, token);
        if (challenge is null)
            return false;

        Span<byte> span = stackalloc byte[challenge.Length + AnswerLength];
        challenge.CopyTo(span);
        answer.CopyTo(span[challenge.Length..]);

        var leadingZeros = SHA256.HashData(span).LeadingZeros();

        return leadingZeros >= Config.HashPow.Difficulty;
    }

    private static int HexValue(char c) => c switch
    {
        >= '0' and <= '9' => c - '0',
        >= 'a' and <= 'f' => c - 'a' + 10,
        >= 'A' and <= 'F' => c - 'A' + 10,
        _ => -1
    };
}

public static class CaptchaServiceExtension
{
    extension(IServiceCollection services)
    {
        internal IServiceCollection AddCaptchaService(IConfiguration configuration)
        {
            var config = configuration.GetSection(nameof(CaptchaConfig)).Get<CaptchaConfig>() ?? new();

            services.Configure<CaptchaConfig>(configuration.GetSection(nameof(CaptchaConfig)));

            return config.Provider switch
            {
                CaptchaProvider.HashPow => services.AddSingleton<ICaptchaService, HashPow>(),
                CaptchaProvider.CloudflareTurnstile => services.AddSingleton<ICaptchaService, CloudflareTurnstile>(),
                CaptchaProvider.Aliyun => services.AddSingleton<ICaptchaService, AliyunCaptcha>(),
                _ => services.AddSingleton<ICaptchaService, CaptchaServiceBase>()
            };
        }
    }
}
