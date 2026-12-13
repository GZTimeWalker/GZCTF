using System.Security.Cryptography;
using System.Text.Json;
using GZCTF.Models.Internal;
using GZCTF.Models.Request.Info;
using GZCTF.Services.Cache;
using Microsoft.Extensions.Caching.Distributed;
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

public sealed class Cap(IOptions<CaptchaConfig> options, ILogger<Cap> logger) : CaptchaServiceBase(options)
{
    // The shared HTTP policy retries POSTs, but siteverify consumes each token once.
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(2)
    }) { Timeout = TimeSpan.FromSeconds(5) };

    private sealed record CapResponse(bool Success);

    public override async Task<bool> VerifyAsync(ModelWithCaptcha model, HttpContext context,
        CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(model.Challenge) || Config?.CapEndpoint is not { } endpoint ||
            string.IsNullOrWhiteSpace(Config.SecretKey))
            return false;

        try
        {
            var request = new { secret = Config.SecretKey, response = model.Challenge };
            using var result = await Client.PostAsJsonAsync(new Uri(endpoint, "siteverify"), request, token);
            if (!result.IsSuccessStatusCode)
                return false;

            var body = await result.Content.ReadAsByteArrayAsync(token);
            var response = JsonSerializer.Deserialize<CapResponse>(body, JsonSerializerOptions.Web);
            return response?.Success == true;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException ||
                                   ex is OperationCanceledException && !token.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Cap verification failed");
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
                .Validate(c => c.Provider != CaptchaProvider.Cap ||
                               c.CapEndpoint is not null && !string.IsNullOrWhiteSpace(c.SecretKey),
                    "Cap requires an HTTPS CapUrl (HTTP for loopback only), a 10-digit hex SiteKey and a SecretKey.")
                .ValidateOnStart();

            return section.GetValue<CaptchaProvider>(nameof(CaptchaConfig.Provider)) switch
            {
                CaptchaProvider.HashPow => services.AddSingleton<ICaptchaService, HashPow>(),
                CaptchaProvider.CloudflareTurnstile => services.AddSingleton<ICaptchaService, CloudflareTurnstile>(),
                CaptchaProvider.Cap => services.AddSingleton<ICaptchaService, Cap>(),
                _ => services.AddSingleton<ICaptchaService, CaptchaServiceBase>()
            };
        }
    }
}
