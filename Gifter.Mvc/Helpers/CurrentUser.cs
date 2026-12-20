using System.Security.Claims;

namespace Gifter.Mvc.Helpers;

public static class CurrentUser
{
    public static int? GetId(ClaimsPrincipal user)
        => user.Identity?.IsAuthenticated == true
           && int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
           && id > 0 ? id : null;

    public static string OwnerKey(int userId) => $"user-{userId}";
}
