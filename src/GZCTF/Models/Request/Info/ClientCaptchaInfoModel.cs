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
        CapEndpoint = config.CapEndpoint?.AbsoluteUri;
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
    /// Public Cap widget endpoint, including the site key
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CapEndpoint { get; set; }

    [JsonIgnore]
    public DateTimeOffset UpdateTimeUtc { get; set; } = DateTimeOffset.UtcNow;
}
