using System.Net.Mime;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using GZCTF.Models.Internal;
using GZCTF.Providers;
using GZCTF.Services.Cache;
using GZCTF.Storage.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace GZCTF.Extensions;

public static class HandlerExtension
{
    private const string CspTemplatePrefix = "default-src 'strict-dynamic' 'nonce-";

    private const string CspTemplateAfterNonce =
        "' 'unsafe-inline' http: https:; style-src 'self' 'unsafe-inline'";

    private const string CspTemplateAfterStyle =
        "; img-src * 'self' data: blob:; font-src * 'self' data:; object-src 'none'; frame-src * https:; " +
        "connect-src 'self' http://127.0.0.1:*";

    private const string CspTemplateSuffix = "; base-uri 'none';";

    private static string GetContentSecurityPolicy(ReadOnlySpan<char> nonce, CaptchaConfig? captchaConfig)
    {
        var builder = new StringBuilder(
            CspTemplatePrefix.Length + 12 + CspTemplateAfterNonce.Length + CspTemplateAfterStyle.Length +
            CspTemplateSuffix.Length + 1024);
        builder.Append(CspTemplatePrefix);
        builder.Append(nonce);
        builder.Append(CspTemplateAfterNonce);

        var aliyun = captchaConfig is { Provider: CaptchaProvider.Aliyun, Aliyun.Valid: true }
            ? captchaConfig.Aliyun
            : null;
        if (aliyun is not null)
            foreach (var source in GetAliyunStyleSources(aliyun))
                builder.Append(' ').Append(source);

        builder.Append(CspTemplateAfterStyle);

        if (aliyun is not null)
            foreach (var source in GetAliyunConnectSources(aliyun))
                builder.Append(' ').Append(source);

        builder.Append(CspTemplateSuffix);
        return builder.ToString();
    }

    private static IEnumerable<string> GetAliyunStyleSources(AliyunCaptchaConfig config)
    {
        yield return "https://g.alicdn.com";
        yield return "https://o.alicdn.com";
        yield return "https://x.alicdn.com";
        yield return string.Equals(config.Region, "sgp", StringComparison.OrdinalIgnoreCase)
            ? "https://static-captcha-sgp.aliyuncs.com"
            : "https://static-captcha.aliyuncs.com";
    }

    private static IEnumerable<string> GetAliyunConnectSources(AliyunCaptchaConfig config)
    {
        var prefix = config.Prefix!;
        var isSingapore = string.Equals(config.Region, "sgp", StringComparison.OrdinalIgnoreCase);

        yield return "https://device.captcha-open.aliyuncs.com";

        if (isSingapore)
        {
            yield return "https://cloudauth-device.ap-southeast-1.aliyuncs.com";
            yield return "https://ap-southeast-1.device.saf.aliyuncs.com";
            yield return "https://cloudauth-device-dualstack.ap-southeast-1.aliyuncs.com";
            yield return "https://upload.captcha-open-southeast.aliyuncs.com";
            yield return "https://upload.captcha-open-southeast-b.aliyuncs.com";
            yield return $"https://{prefix}.captcha-open-southeast.aliyuncs.com";
            yield return $"https://{prefix}.captcha-open-southeast-b.aliyuncs.com";
            yield return $"https://{prefix}.captcha-open-southeast-dual.aliyuncs.com";
            yield return $"https://{prefix}.captcha-open-southeast-dual-b.aliyuncs.com";
            yield return $"https://{prefix}-verify.captcha-open-southeast.aliyuncs.com";
            yield return $"https://{prefix}-verify.captcha-open-southeast-b.aliyuncs.com";
            yield return "https://static-captcha-sgp.aliyuncs.com";
        }
        else
        {
            yield return "https://cloudauth-device.aliyuncs.com";
            yield return "https://cn-shanghai.device.saf.aliyuncs.com";
            yield return "https://cloudauth-device-dualstack.cn-shanghai.aliyuncs.com";
            yield return "https://upload.captcha-open.aliyuncs.com";
            yield return "https://upload.captcha-open-b.aliyuncs.com";
            yield return $"https://{prefix}.captcha-open.aliyuncs.com";
            yield return $"https://{prefix}.captcha-open-b.aliyuncs.com";
            yield return $"https://{prefix}.captcha-open-dual.aliyuncs.com";
            yield return $"https://{prefix}.captcha-open-dual-b.aliyuncs.com";
            yield return $"https://{prefix}-verify.captcha-open.aliyuncs.com";
            yield return $"https://{prefix}-verify.captcha-open-b.aliyuncs.com";
            yield return "https://static-captcha.aliyuncs.com";
        }

        yield return "https://g.alicdn.com";
        yield return "https://o.alicdn.com";
        yield return "https://x.alicdn.com";
        yield return "data:";
        yield return "blob:";
    }

    private static readonly DistributedCacheEntryOptions
        StaticCacheOptions = new() { SlidingExpiration = TimeSpan.FromDays(7) };

    private static readonly HashSet<string> SupportedCultures = Server.SupportedCultures
        .Select(c => c.ToLower()).ToHashSet();

    private static readonly HashSet<string> ShortSupportedCultures = SupportedCultures
        .Select(c => c.Split('-')[0]).ToHashSet();

    private static readonly string NoCacheHeaderValue = new CacheControlHeaderValue
    {
        NoCache = true,
        NoStore = true,
        MustRevalidate = true,
        MaxAge = TimeSpan.Zero
    }.ToString();

    private static string _indexTemplate = string.Empty;

    extension(IConfigurationBuilder builder)
    {
        public void AddEntityConfiguration(Action<DbContextOptionsBuilder> optionsAction) =>
            builder.Add(new EntityConfigurationSource(optionsAction));
    }

    extension(WebApplication app)
    {
        public void UseCustomFavicon() =>
            app.MapGet("/favicon.webp", FaviconHandler);

        public void UseIndexAsync()
        {
            var index = app.Environment.WebRootFileProvider.GetFileInfo("index.html");

            if (!index.Exists || index.PhysicalPath is null)
            {
                app.MapFallback(context =>
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    context.Response.ContentType = MediaTypeNames.Text.Html;
                    return Task.CompletedTask;
                });
                return;
            }

            _indexTemplate = File.ReadAllText(index.PhysicalPath);
            app.MapFallback(IndexHandler);
        }
    }

    private static string GetETag(StringSegment hash) => $"\"favicon-{hash}\"";

    private static async Task<IResult> FaviconHandler(
        CacheHelper cache,
        HttpContext context,
        IBlobStorage storage,
        IOptionsSnapshot<GlobalConfig> globalConfig,
        CancellationToken token = default)
    {
        var hash = await cache.GetStringAsync(CacheKey.Favicon, token);
        if (hash is null)
        {
            hash = globalConfig.Value.FaviconHash;
            if (hash is null || !Codec.FileHashRegex().IsMatch(hash))
                goto FallbackToDefaultIcon;
        }

        var eTag = GetETag(hash[..8]);
        if (context.Request.Headers.IfNoneMatch == eTag)
            return Results.StatusCode(StatusCodes.Status304NotModified);

        if (hash == Program.DefaultFaviconHash)
            goto SendDefaultIcon;

        var path = StoragePath.Combine(PathHelper.Uploads, hash[..2], hash[2..4], hash);
        if (!await storage.ExistsAsync(path, token))
            goto FallbackToDefaultIcon;

        await cache.SetStringAsync(CacheKey.Favicon, hash, StaticCacheOptions, token);
        var stream = await storage.OpenReadAsync(path, token);

        return Results.File(
            stream,
            MediaTypeNames.Image.Webp,
            "favicon.webp",
            entityTag: EntityTagHeaderValue.Parse(eTag));

    FallbackToDefaultIcon:

        eTag = GetETag(Program.DefaultFaviconHash[..8]);
        await cache.SetStringAsync(CacheKey.Favicon, Program.DefaultFaviconHash, StaticCacheOptions, token);

    SendDefaultIcon:

        return Results.File(
            Program.DefaultFavicon,
            MediaTypeNames.Image.Webp,
            "favicon.webp",
            entityTag: EntityTagHeaderValue.Parse(eTag));
    }

    private static string ExtractLanguage(StringValues acceptLanguage)
    {
        if (StringValues.IsNullOrEmpty(acceptLanguage))
            return "en-us";

        var input = acceptLanguage.ToString();
        if (input.Length > 100)
            return "en-us";

        var tokenizer = new StringTokenizer(input, [',']);
        foreach (var segment in tokenizer)
        {
            var entry = segment;
            if (!entry.HasValue)
                continue;

            var semiIndex = entry.IndexOf(';');
            if (semiIndex >= 0)
                entry = entry.Subsegment(0, semiIndex);

            entry = entry.Trim();
            if (!entry.HasValue)
                continue;

            var culture = entry.ToString().ToLowerInvariant();

            if (SupportedCultures.Contains(culture))
                return culture;

            if (culture == "*")
                return "en-us";

            var dashIndex = culture.IndexOf('-');
            if (dashIndex <= 0)
                continue;

            var shortCulture = culture[..dashIndex];
            if (ShortSupportedCultures.Contains(shortCulture))
                return shortCulture;
        }

        return "en-us";
    }

    private static async Task<IResult> IndexHandler(
        CacheHelper cacheHelper,
        HttpContext context,
        IOptionsSnapshot<GlobalConfig> globalConfig,
        IOptionsSnapshot<CaptchaConfig> captchaConfig,
        CancellationToken token = default)
    {
        if (context.Request.Method != HttpMethods.Get && context.Request.Method != HttpMethods.Head)
            return Results.StatusCode(StatusCodes.Status405MethodNotAllowed);

        var content = await cacheHelper.GetStringAsync(CacheKey.Index, token);

        if (content is null)
        {
            var config = globalConfig.Value;
            var title = HtmlEncoder.Default.Encode(config.Platform);
            var description = HtmlEncoder.Default.Encode(config.Description ?? GlobalConfig.DefaultDescription);
            content = _indexTemplate.Replace("%title%", title).Replace("%description%", description);

            await cacheHelper.SetStringAsync(CacheKey.Index, content, StaticCacheOptions, token);
        }

        var builder = new StringBuilder(content, content.Length + 200);

        var acceptLanguage = context.Request.Headers.AcceptLanguage;
        builder.Replace("%lang%", ExtractLanguage(acceptLanguage));

        // ReSharper disable once StringLiteralTypo
        const string charSet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

        Span<char> nonce = stackalloc char[12];
        RandomNumberGenerator.GetItems(charSet, nonce);

        context.Response.Headers.ContentSecurityPolicy = GetContentSecurityPolicy(nonce, captchaConfig.Value);
        context.Response.Headers.CacheControl = NoCacheHeaderValue;
        builder.Replace("%nonce%", nonce);

        return Results.Text(builder.ToString(), MediaTypeNames.Text.Html);
    }
}
