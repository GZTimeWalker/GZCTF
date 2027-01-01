namespace GZCTF.Models.Request.Admin;

/// <summary>
/// A field of a user that matched an admin search
/// </summary>
public class UserSearchMatchModel
{
    /// <summary>
    /// Field name (built-in field name or metadata key)
    /// </summary>
    public string Field { get; set; } = string.Empty;

    /// <summary>
    /// Matched field value
    /// </summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>
    /// Whether the match comes from a custom metadata field
    /// </summary>
    public bool IsMetadata { get; set; }
}

/// <summary>
/// A user search result with the fields that matched
/// </summary>
public class UserSearchResultModel
{
    /// <summary>
    /// User information
    /// </summary>
    public UserInfoModel User { get; set; } = null!;

    /// <summary>
    /// Matched fields
    /// </summary>
    public UserSearchMatchModel[] Matches { get; set; } = [];
}
