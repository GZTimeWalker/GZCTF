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
        SiteKey = config.SiteKey ?? string.Empty;

        if (config.Provider != CaptchaProvider.Aliyun)
            return;

        if (!config.Aliyun.Valid)
        {
            Type = CaptchaProvider.None;
            return;
        }

        Params = new Dictionary<string, string>
        {
            ["region"] = config.Aliyun.Region,
            ["prefix"] = config.Aliyun.Prefix!,
            ["sceneId"] = config.Aliyun.SceneId!
        };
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
    /// Provider specific client parameters
    /// </summary>
    public Dictionary<string, string> Params { get; set; } = [];

    [JsonIgnore]
    public DateTimeOffset UpdateTimeUtc { get; set; } = DateTimeOffset.UtcNow;
}
