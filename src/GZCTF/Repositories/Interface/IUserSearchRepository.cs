namespace GZCTF.Repositories.Interface;

/// <summary>
/// A field of a user that matched an admin search
/// </summary>
/// <param name="Field">Built-in field name or metadata key</param>
/// <param name="Value">Matched field value</param>
/// <param name="IsMetadata">Whether the match comes from a custom metadata field</param>
public sealed record UserSearchMatch(string Field, string Value, bool IsMetadata);

/// <summary>
/// A user returned by an admin search with the fields that matched
/// </summary>
/// <param name="User">Matched user</param>
/// <param name="Matches">Matched fields ordered by the search contract</param>
public sealed record UserSearchResult(UserInfo User, UserSearchMatch[] Matches);

public interface IUserSearchRepository : IRepository
{
    /// <summary>
    /// Search users by hint
    /// </summary>
    /// <param name="hint">Search hint; blank or NUL-containing hints return an empty result</param>
    /// <param name="token">Cancellation token</param>
    /// <returns>Users with matched fields, ordered by user Id, at most 30</returns>
    Task<UserSearchResult[]> SearchAsync(string? hint, CancellationToken token = default);
}
