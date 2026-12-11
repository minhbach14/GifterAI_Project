using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace Gifter.Mvc.Services;

public sealed class BrowserIdentity(IDataProtectionProvider protection)
{
    private const string CookieName = "Gifter.Browser";
    private readonly IDataProtector _protector = protection.CreateProtector("Gifter.Browser.v1");

    public string? Read(HttpContext context)
    {
        if (!context.Request.Cookies.TryGetValue(CookieName, out var cookie))
            return null;

        try
        {
            var id = _protector.Unprotect(cookie);
            return Guid.TryParseExact(id, "N", out _) ? id : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public void Ensure(HttpContext context)
    {
        if (Read(context) is not null)
            return;

        context.Response.Cookies.Append(CookieName, _protector.Protect(Guid.NewGuid().ToString("N")), new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps,
            MaxAge = TimeSpan.FromDays(180),
            IsEssential = true
        });
    }
}
