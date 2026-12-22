using System.Text.Json;
using Gifter.Mvc.Models;

namespace Gifter.Mvc.Services;

public sealed class WishlistService(IHttpContextAccessor accessor)
{
    public const int MaxItems = 100;
    private ISession Session => accessor.HttpContext!.Session;
    private static string SessionKey(int userId) => $"gifter-wishlist-{userId}";

    public List<WishlistItem> Get(int userId)
    {
        var json = Session.GetString(SessionKey(userId));
        if (string.IsNullOrEmpty(json)) return [];
        try
        {
            return (JsonSerializer.Deserialize<List<WishlistItem>>(json) ?? [])
                .OfType<WishlistItem>().Take(MaxItems).ToList();
        }
        catch (JsonException) { return []; }
    }

    public int Count(int userId) => Get(userId).Count;

    // Không chấp nhận link HTTP, userinfo, port lạ hoặc host giả mạo.
    private static Uri? Https(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 2048 ||
            !Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort ||
            uri.UserInfo.Length != 0 || string.IsNullOrEmpty(uri.Host))
            return null;
        return uri;
    }

    private static bool OnHost(Uri uri, string host) =>
        uri.IdnHost.Equals(host, StringComparison.OrdinalIgnoreCase) ||
        uri.IdnHost.EndsWith("." + host, StringComparison.OrdinalIgnoreCase);

    public static WishlistItem? Validate(WishlistChange change)
    {
        var platform = change.Platform?.Trim().ToLowerInvariant() switch
        {
            "tiki" => "Tiki",
            "lazada" => "Lazada",
            "tiktok shop" => "TikTok Shop",
            _ => null
        };
        var url = Https(change.Url);
        if (platform is null || url is null || change.Saved is null) return null;
        var validHost = platform switch
        {
            "Tiki" => OnHost(url, "tiki.vn"),
            "Lazada" => OnHost(url, "lazada.vn"),
            "TikTok Shop" => OnHost(url, "tiktok.com"),
            _ => false
        };
        if (!validHost || url.AbsolutePath == "/" ||
            url.AbsolutePath.TrimEnd('/').Equals("/search", StringComparison.OrdinalIgnoreCase))
            return null;
        // Giữ query để không mất ID sản phẩm, biến thể hoặc affiliate link.
        // Fragment không phải định danh sản phẩm.
        var clean = new UriBuilder(url) { Fragment = "" }.Uri.AbsoluteUri;
        var name = change.Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 500 ||
            change.Price <= 0 || change.Price > 1_000_000_000)
            return null;
        var image = Https(change.ImageUrl)?.AbsoluteUri;
        return new WishlistItem(platform + "|" + clean, platform, name,
            change.Price, url.AbsoluteUri, image, DateTimeOffset.UtcNow);
    }

    // Set theo trạng thái mong muốn: retry không tạo bản sao.
    public bool Set(int userId, WishlistItem item, bool saved)
    {
        var items = Get(userId);
        var index = items.FindIndex(x => x.Key == item.Key);
        if (saved)
        {
            if (index >= 0) return true;
            if (items.Count >= MaxItems) return false;
            items.Insert(0, item);
        }
        else
        {
            if (index < 0) return true;
            items.RemoveAt(index);
        }
        if (items.Count == 0) Clear(userId);
        else Session.SetString(SessionKey(userId), JsonSerializer.Serialize(items));
        return true;
    }

    public void Clear(int userId) => Session.Remove(SessionKey(userId));
}
