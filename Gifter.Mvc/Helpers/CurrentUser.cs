using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Gifter.Mvc.Helpers;

public static class CurrentUser
{
    public static int? GetId(ClaimsPrincipal user)
        => user.Identity?.IsAuthenticated == true
           && int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
           && id > 0 ? id : null;

    // Chỉ lưu dấu vân tay của password hash trong cookie đã được bảo vệ.
    // Đổi mật khẩu sẽ khiến các cookie Admin cũ không còn hợp lệ.
    public const string AdminSessionClaim = "gifter:admin-session";

    public static string AdminSessionVersion(string passwordHash) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)));

    public static string OwnerKey(int userId) => $"user-{userId}";
}
