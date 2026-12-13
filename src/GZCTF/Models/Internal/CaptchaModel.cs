using System.Text.Json.Serialization;

// ReSharper disable UnusedMember.Global
// ReSharper disable ClassNeverInstantiated.Global

namespace GZCTF.Models.Internal;

/// <summary>
/// Request Model from Cloudflare Turnstile Verify API
/// </summary>
public class TurnstileRequestModel
{
    [JsonPropertyName("secret")]
    public string Secret { get; set; } = string.Empty;

    [JsonPropertyName("response")]
    public string Response { get; set; } = string.Empty;

    // ReSharper disable once StringLiteralTypo
    [JsonPropertyName("remoteip")]
    public string RemoteIp { get; set; } = string.Empty;

    [JsonPropertyName("idempotency_key")]
    public string IdempotencyKey { get; set; } = string.Empty;
}

/// <summary>
/// Response Model from Cloudflare Turnstile Verify API
/// </summary>
public class TurnstileResponseModel
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("challenge_ts")]
    public DateTimeOffset ChallengeTimeStamp { get; set; }

    [JsonPropertyName("hostname")]
    public string Hostname { get; set; } = string.Empty;

    [JsonPropertyName("action")]
    public string Action { get; set; } = string.Empty;

    [JsonPropertyName("error-codes")]
    public List<string> ErrorCodes { get; set; } = [];
}

public class AliyunVerifyResponseModel
{
    [JsonPropertyName("RequestId")]
    public string? RequestId { get; set; }

    [JsonPropertyName("Success")]
    public bool Success { get; set; }

    [JsonPropertyName("Code")]
    public string? Code { get; set; }

    [JsonPropertyName("Message")]
    public string? Message { get; set; }

    [JsonPropertyName("Result")]
    public AliyunVerifyResultModel? Result { get; set; }
}

public class AliyunVerifyResultModel
{
    [JsonPropertyName("VerifyResult")]
    public bool VerifyResult { get; set; }

    [JsonPropertyName("VerifyCode")]
    public string? VerifyCode { get; set; }

    [JsonPropertyName("CertifyId")]
    public string? CertifyId { get; set; }
}
