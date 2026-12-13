using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GZCTF.Models.Internal;
using Microsoft.Extensions.Options;

namespace GZCTF.Services;

internal static class AliyunAcs3Signer
{
    internal const string Algorithm = "ACS3-HMAC-SHA256";

    public static string HashHex(ReadOnlySpan<byte> data) =>
        Convert.ToHexStringLower(SHA256.HashData(data));

    public static string Sign(
        string method,
        string canonicalUri,
        string canonicalQuery,
        IReadOnlyDictionary<string, string> headers,
        ReadOnlySpan<byte> payload,
        string accessKeyId,
        string accessKeySecret)
    {
        var normalized = headers
            .Select(pair => new KeyValuePair<string, string>(pair.Key.ToLowerInvariant(), pair.Value.Trim()))
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .ToArray();

        var payloadHash = HashHex(payload);
        var canonicalHeaders = string.Concat(normalized.Select(pair => $"{pair.Key}:{pair.Value}\n"));
        var signedHeaders = string.Join(';', normalized.Select(pair => pair.Key));
        var canonicalRequest = string.Join("\n",
            method.ToUpperInvariant(),
            canonicalUri,
            canonicalQuery,
            canonicalHeaders,
            signedHeaders,
            payloadHash);
        var stringToSign = $"{Algorithm}\n{HashHex(Encoding.UTF8.GetBytes(canonicalRequest))}";
        var signature = Convert.ToHexStringLower(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(accessKeySecret),
            Encoding.UTF8.GetBytes(stringToSign)));

        return $"{Algorithm} Credential={accessKeyId},SignedHeaders={signedHeaders},Signature={signature}";
    }
}

public sealed class AliyunCaptcha : CaptchaServiceBase
{
    private const string ApiAction = "VerifyIntelligentCaptcha";
    private const string ApiVersion = "2023-03-05";
    private const string EndpointPath = "/";

    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);

    private readonly HttpClient _httpClient;
    private readonly ILogger<AliyunCaptcha> _logger;

    public AliyunCaptcha(IOptions<CaptchaConfig>? options, ILogger<AliyunCaptcha> logger)
        : this(options, logger, new HttpClient { Timeout = RequestTimeout }) { }

    internal AliyunCaptcha(IOptions<CaptchaConfig>? options, ILogger<AliyunCaptcha> logger, HttpClient httpClient)
        : base(options)
    {
        _httpClient = httpClient;
        _logger = logger;

        if (Config?.Provider == CaptchaProvider.Aliyun && !Config.Aliyun.Valid)
            _logger.LogWarning(
                "Aliyun captcha is selected but configuration is incomplete; captcha verification will be skipped.");
    }

    public override async Task<bool> VerifyAsync(ModelWithCaptcha model, HttpContext context,
        CancellationToken token = default)
    {
        var config = Config?.Aliyun;
        if (config is null || !config.Valid)
            return true;

        if (string.IsNullOrWhiteSpace(model.Challenge))
            return false;

        var failureMode = Config!.FailureMode;

        try
        {
            using var request = CreateVerifyRequest(config, model.Challenge);
            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);

            if (!response.IsSuccessStatusCode)
            {
                if ((int)response.StatusCode >= 500 || response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    _logger.LogWarning(
                        "Aliyun captcha verification is unavailable (HTTP {StatusCode}); applying failure mode {FailureMode}.",
                        (int)response.StatusCode, failureMode);
                    return failureMode == CaptchaFailureMode.Allow;
                }

                _logger.LogWarning("Aliyun captcha verification was rejected (HTTP {StatusCode}).",
                    (int)response.StatusCode);
                return false;
            }

            var result = await response.Content.ReadFromJsonAsync<AliyunVerifyResponseModel>(token);
            var valid = result is { Success: true, Result.VerifyResult: true };
            if (!valid)
                _logger.LogWarning(
                    "Aliyun captcha verification failed (Code: {Code}, VerifyCode: {VerifyCode}).",
                    result?.Code, result?.Result?.VerifyCode);

            return valid;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.LogWarning(ex,
                "Aliyun captcha verification request failed; applying failure mode {FailureMode}.", failureMode);
            return failureMode == CaptchaFailureMode.Allow;
        }
    }

    internal static HttpRequestMessage CreateVerifyRequest(AliyunCaptchaConfig config, string captchaVerifyParam)
    {
        var endpoint = config.ResolveEndpoint();
        var baseUri = endpoint.Contains("://", StringComparison.Ordinal)
            ? new Uri(endpoint, UriKind.Absolute)
            : new Uri($"https://{endpoint}", UriKind.Absolute);
        var uri = new Uri(baseUri.GetLeftPart(UriPartial.Authority) + EndpointPath, UriKind.Absolute);
        var host = uri.IsDefaultPort ? uri.Host : uri.Authority;

        var form =
            $"CaptchaVerifyParam={Uri.EscapeDataString(captchaVerifyParam)}" +
            $"&SceneId={Uri.EscapeDataString(config.SceneId!)}";
        var payload = Encoding.UTF8.GetBytes(form);

        var payloadHash = AliyunAcs3Signer.HashHex(payload);
        var date = DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        var nonce = Guid.NewGuid().ToString("N");

        var headers = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["content-type"] = "application/x-www-form-urlencoded",
            ["host"] = host,
            ["x-acs-action"] = ApiAction,
            ["x-acs-content-sha256"] = payloadHash,
            ["x-acs-date"] = date,
            ["x-acs-signature-nonce"] = nonce,
            ["x-acs-version"] = ApiVersion
        };

        var authorization = AliyunAcs3Signer.Sign(
            HttpMethod.Post.Method, EndpointPath, string.Empty, headers, payload,
            config.AccessKeyId!, config.AccessKeySecret!);

        var content = new ByteArrayContent(payload);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/x-www-form-urlencoded");

        var request = new HttpRequestMessage(HttpMethod.Post, uri) { Content = content };
        request.Headers.Host = host;
        request.Headers.TryAddWithoutValidation("x-acs-action", ApiAction);
        request.Headers.TryAddWithoutValidation("x-acs-content-sha256", payloadHash);
        request.Headers.TryAddWithoutValidation("x-acs-date", date);
        request.Headers.TryAddWithoutValidation("x-acs-signature-nonce", nonce);
        request.Headers.TryAddWithoutValidation("x-acs-version", ApiVersion);
        var separator = authorization.IndexOf(' ');
        request.Headers.Authorization = new AuthenticationHeaderValue(
            authorization[..separator], authorization[(separator + 1)..]);
        return request;
    }
}
