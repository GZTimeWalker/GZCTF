using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace GZCTF.Services;

/// <summary>
/// Resolve the user once per request and share it between authorization filters
/// and controllers.
/// </summary>
public sealed class CurrentUserAccessor(UserManager<UserInfo> userManager)
{
    private Task<UserInfo?>? _userTask;

    public Task<UserInfo?> GetAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated is not true)
            return Task.FromResult<UserInfo?>(null);

        return _userTask ??= userManager.GetUserAsync(principal);
    }
}
