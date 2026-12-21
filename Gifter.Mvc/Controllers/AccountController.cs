using System.Security.Claims;
using Gifter.Mvc.Data;
using Gifter.Mvc.Helpers;
using Gifter.Mvc.Models;
using Gifter.Mvc.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AccountController : Controller
{
    private readonly GifterContext _db;
    private readonly IConfiguration _config;
    private const int MaxAvatarSize = 1024 * 1024;
    private readonly PasswordHasher<AppUser> _hasher = new();

    public AccountController(GifterContext db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Register() => User.Identity?.IsAuthenticated == true
        ? RedirectToAction(nameof(Index)) : View(new RegisterViewModel());

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    [EnableRateLimiting("account-auth")]
    public async Task<IActionResult> Register(RegisterViewModel vm)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction(nameof(Index));
        if (!ModelState.IsValid) return View(vm);
        var email = vm.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email))
        {
            ModelState.AddModelError(nameof(vm.Email), "Email này đã được đăng ký");
            return View(vm);
        }
        var user = new AppUser
        {
            Email = email,
            FullName = vm.FullName.Trim(),
            Role = Roles.Customer
        };
        user.PasswordHash = _hasher.HashPassword(user, vm.Password);
        _db.Users.Add(user);
        var welcomeCredits = Math.Clamp(_config.GetValue("AiUsage:WelcomeCredits", 5), 1, 100);
        _db.UserAiEntitlements.Add(new UserAiEntitlement
        {
            User = user,
            TotalCredits = welcomeCredits,
            RemainingCredits = welcomeCredits,
            ActivatedAt = DateTime.UtcNow,
            ExpiresAt = null
        });
        // Một SaveChanges: tạo user và khoản tặng cùng transaction.
        try { await _db.SaveChangesAsync(); }
        // xử lý hai yêu cầu đăng ký cùng email đồng thời.
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
        {
            ModelState.AddModelError(nameof(vm.Email), "Email này đã được đăng ký");
            return View(vm);
        }
        await SignInAsync(user, isPersistent: false);
        return RedirectToAction("Index", "Home", new { area = "" });
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null) => User.Identity?.IsAuthenticated == true
        ? RedirectToAction(nameof(Index)) : View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    [EnableRateLimiting("account-auth")]
    public async Task<IActionResult> Login(LoginViewModel vm)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction(nameof(Index));
        if (!ModelState.IsValid) return View(vm);
        var email = vm.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user == null || _hasher.VerifyHashedPassword(user, user.PasswordHash, vm.Password)
            == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError("", "Email hoặc mật khẩu không đúng");
            return View(vm);
        }
        await SignInAsync(user, vm.RememberMe);
        if (Url.IsLocalUrl(vm.ReturnUrl)) return LocalRedirect(vm.ReturnUrl!);
        return RedirectToAction("Index", "Home", new { area = "" });
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home", new { area = "" });
    }

    [HttpGet, AllowAnonymous]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    // 9.3 Hồ sơ của tài khoản đang đăng nhập.
    [Authorize, HttpGet]
    public async Task<IActionResult> Index(bool edit = false, CancellationToken ct = default)
    {
        if (CurrentUser.GetId(User) is not int id) return await InvalidAccountAsync();
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return await InvalidAccountAsync();
        return View(await BuildProfileAsync(user, null, edit, ct));
    }

    [Authorize, HttpGet]
    public IActionResult EditProfile() => RedirectToAction(nameof(Index), new { edit = true });

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<IActionResult> EditProfile([Bind(Prefix = "Edit")] ProfileViewModel vm, CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return await InvalidAccountAsync();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return await InvalidAccountAsync();

        var fullName = vm.FullName?.Trim() ?? "";
        var username = string.IsNullOrWhiteSpace(vm.Username) ? null : vm.Username.Trim().ToLowerInvariant();
        if (fullName.Length < 2)
            ModelState.AddModelError("Edit.FullName", "Họ tên phải có ít nhất 2 ký tự.");
        if (username != null && await _db.Users.AnyAsync(u => u.Id != id && u.Username == username, ct))
            ModelState.AddModelError("Edit.Username", "Tên người dùng đã được sử dụng.");
        if (vm.AvatarTheme is not ("violet" or "rose" or "sage"))
            ModelState.AddModelError("Edit.AvatarTheme", "Màu ảnh đại diện không hợp lệ.");

        byte[]? avatarData = null;
        string? avatarContentType = null;
        if (vm.Avatar is { } file)
        {
            if (file.Length == 0 || file.Length > MaxAvatarSize)
                ModelState.AddModelError("Edit.Avatar", "Ảnh đại diện tối đa 1 MB.");
            else if (file.ContentType is not ("image/jpeg" or "image/png"))
                ModelState.AddModelError("Edit.Avatar", "Chỉ hỗ trợ JPEG hoặc PNG.");
            else
            {
                using var stream = new MemoryStream();
                await file.CopyToAsync(stream, ct);
                avatarData = stream.ToArray();
                avatarContentType = GetAvatarContentType(avatarData);
                if (avatarContentType != file.ContentType)
                    ModelState.AddModelError("Edit.Avatar", "Dữ liệu không đúng định dạng JPEG hoặc PNG.");
            }
        }

        if (!ModelState.IsValid)
            return View(nameof(Index), await BuildProfileAsync(user, vm, true, ct));

        user.FullName = fullName;
        user.Username = username;
        user.Bio = string.IsNullOrWhiteSpace(vm.Bio) ? null : vm.Bio.Trim();
        user.Phone = string.IsNullOrWhiteSpace(vm.Phone) ? null : vm.Phone.Trim();
        user.AvatarTheme = vm.AvatarTheme;
        if (avatarData != null && avatarContentType != null)
        {
            user.AvatarData = avatarData;
            user.AvatarContentType = avatarContentType;
        }
        else if (vm.RemoveAvatar)
        {
            user.AvatarData = null;
            user.AvatarContentType = null;
        }
        user.ShowAiUsage = vm.ShowAiUsage;
        user.ShowChatHistory = vm.ShowChatHistory;
        user.ShowOrders = vm.ShowOrders;
        user.ShowActivity = vm.ShowActivity;

        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
        {
            await _db.Entry(user).ReloadAsync(ct);
            if (_db.Entry(user).State == EntityState.Detached) return await InvalidAccountAsync();
            ModelState.AddModelError("Edit.Username", "Tên người dùng đã được sử dụng.");
            return View(nameof(Index), await BuildProfileAsync(user, vm, true, ct));
        }

        await RefreshUserCookieAsync(user);
        TempData["Success"] = "Đã cập nhật hồ sơ.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize, HttpGet]
    public async Task<IActionResult> Avatar(CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        var avatar = await _db.Users.AsNoTracking().Where(u => u.Id == id)
            .Select(u => new { u.AvatarData, u.AvatarContentType }).FirstOrDefaultAsync(ct);
        if (avatar is null || avatar.AvatarData is not { Length: > 0 } ||
            avatar.AvatarContentType is not ("image/png" or "image/jpeg"))
            return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(avatar.AvatarData, avatar.AvatarContentType!);
    }

    private async Task<ProfileDashboardViewModel> BuildProfileAsync(AppUser user,
        ProfileViewModel? editModel, bool openEditor, CancellationToken ct)
    {
        var vm = new ProfileDashboardViewModel
        {
            FullName = user.FullName, Username = user.Username, Bio = user.Bio,
            Email = user.Email, Phone = user.Phone, Role = user.Role, CreatedAt = user.CreatedAt,
            Initials = GetInitials(user.FullName), AvatarTheme = user.AvatarTheme,
            HasAvatar = user.AvatarData is { Length: > 0 }, OpenEditor = openEditor,
            ShowAiUsage = user.ShowAiUsage, ShowChatHistory = user.ShowChatHistory,
            ShowOrders = user.ShowOrders, ShowActivity = user.ShowActivity,
            QuotaEnforced = true,
            Edit = editModel ?? new ProfileViewModel
            {
                FullName = user.FullName, Username = user.Username, Bio = user.Bio,
                Phone = user.Phone, AvatarTheme = user.AvatarTheme,
                ShowAiUsage = user.ShowAiUsage, ShowChatHistory = user.ShowChatHistory,
                ShowOrders = user.ShowOrders, ShowActivity = user.ShowActivity
            }
        };
        await LoadProfileStatisticsAsync(vm, user.Id, ct);
        return vm;
    }

    private async Task LoadProfileStatisticsAsync(ProfileDashboardViewModel vm, int userId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        if (vm.ShowChatHistory)
            vm.ChatCount = await _db.ChatConversations.CountAsync(c => c.UserId == userId && !c.IsDeleted, ct);
        if (vm.Role == Roles.Customer && vm.ShowOrders)
            vm.OrderCount = await _db.Orders.CountAsync(o => o.UserId == userId, ct);
        if (vm.ShowAiUsage)
        {
            vm.TotalUsedCredits = await _db.AiUsageLogs.CountAsync(l => l.UserId == userId && l.Status == AiUsageStatus.Succeeded, ct);
            vm.RemainingCredits = await _db.UserAiEntitlements
                .Where(e => e.UserId == userId && e.ActivatedAt <= now && (e.ExpiresAt == null || e.ExpiresAt > now))
                .SumAsync(e => (long)e.RemainingCredits, ct);
        }
        if (vm.ShowActivity)
        {
            // Dùng UTC+7 cho biểu đồ người dùng Việt Nam; dữ liệu DB vẫn theo UTC.
            var today = now.AddHours(7).Date;
            var start = today.AddDays(-6);
            var fromUtc = start.AddHours(-7);
            var toUtc = today.AddDays(1).AddHours(-7);
            var timestamps = await _db.AiUsageLogs.AsNoTracking()
                .Where(l => l.UserId == userId && l.Status == AiUsageStatus.Succeeded &&
                    l.UpdatedAt >= fromUtc && l.UpdatedAt < toUtc)
                .Select(l => l.UpdatedAt).ToListAsync(ct);
            var daily = timestamps.GroupBy(t => t.AddHours(7).Date)
                .ToDictionary(g => g.Key, g => g.Count());
            vm.ActivityDays = Enumerable.Range(0, 7).Select(i =>
                new ProfileActivityDay(start.AddDays(i), daily.GetValueOrDefault(start.AddDays(i)))).ToList();
        }
    }

    private static string GetInitials(string name)
    {
        var words = name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return words.Length switch
        {
            0 => "U",
            1 => words[0][..Math.Min(2, words[0].Length)].ToUpperInvariant(),
            _ => $"{words[0][0]}{words[^1][0]}".ToUpperInvariant()
        };
    }

    // Kiểm tra chữ ký ngắn; chưa phải giải mã/toàn kiểm nội dung ảnh.
    private static string? GetAvatarContentType(byte[] data)
    {
        if (data.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) return "image/png";
        if (data.AsSpan().StartsWith(new byte[] { 255, 216, 255 })) return "image/jpeg";
        return null;
    }

    private async Task<IActionResult> InvalidAccountAsync()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Challenge(CookieAuthenticationDefaults.AuthenticationScheme);
    }

    private async Task RefreshUserCookieAsync(AppUser user)
    {
        var ticket = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        if (!ticket.Succeeded || ticket.Principal?.Identity is not ClaimsIdentity ci) return;
        foreach (var claim in ci.FindAll(ClaimTypes.Name).ToArray()) ci.RemoveClaim(claim);
        ci.AddClaim(new Claim(ClaimTypes.Name, user.FullName));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            ticket.Principal, ticket.Properties);
    }

    private async Task SignInAsync(AppUser user, bool isPersistent)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role)
        };
        if (user.Role == Roles.Admin)
            claims.Add(new Claim(CurrentUser.AdminSessionClaim,
                CurrentUser.AdminSessionVersion(user.PasswordHash)));

        var identity = new ClaimsIdentity(claims,
            CookieAuthenticationDefaults.AuthenticationScheme);
        var properties = new AuthenticationProperties { IsPersistent = isPersistent };
        // Rieng tai khoan Admin không ghi nhớ dài hạn, tối đa 8 giờ.
        if (user.Role == Roles.Admin)
        {
            properties.IsPersistent = false;
            properties.ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8);
            properties.AllowRefresh = false;
        }
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity), properties);
    }
}
