using System.Text.Json.Serialization;
using GZCTF.Models.Internal;
using MemoryPack;

namespace GZCTF.Models.Request.Info;

/// <summary>
/// Client CAPTCHA information
/// </summary>
[MemoryPackable]
public partial class ClientCaptchaInfoModel
{
    [MemoryPackConstructor]
    public ClientCaptchaInfoModel() { }

    public ClientCaptchaInfoModel(CaptchaConfig? config)
    {
        if (config is null)
            return;

        Type = config.Provider;
        if (Type == CaptchaProvider.Aliyun)
            Aliyun = new(config.Aliyun.Region, config.Aliyun.Prefix, config.Aliyun.SceneId);
        else
            SiteKey = config.SiteKey ?? string.Empty;
    }

    /// <summary>
    /// Captcha Provider Type
    /// </summary>
    public CaptchaProvider Type { get; set; } = CaptchaProvider.None;

    /// <summary>
    /// Site Key
    /// </summary>
    public string SiteKey { get; set; } = string.Empty;

    /// <summary>
    /// Public Alibaba Cloud CAPTCHA settings
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AliyunCaptchaInfo? Aliyun { get; set; }

    [JsonIgnore]
    public DateTimeOffset UpdateTimeUtc { get; set; } = DateTimeOffset.UtcNow;
}

[MemoryPackable]
public partial record AliyunCaptchaInfo(string Region, string Prefix, string SceneId);
