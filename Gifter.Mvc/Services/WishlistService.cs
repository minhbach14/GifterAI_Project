using Gifter.Mvc.Helpers;
using Gifter.Mvc.Models;
using Gifter.Mvc.Services.ProductSearch;
using Gifter.Mvc.ViewModels;

namespace Gifter.Mvc.Services;

public enum WishlistToggleResult { Added, Removed, InvalidProduct, Full }

public interface IWishlistService
{
    IReadOnlyList<WishlistItem> GetItems();
    bool Contains(string url);
    WishlistToggleResult Toggle(WishlistInput input);
    void Remove(string url);
}

// Danh sách yêu thích tạm trong Session. Khi có tài khoản, thay lớp này bằng bản lưu SQLite.
public sealed class SessionWishlistService(IHttpContextAccessor accessor) : IWishlistService
{
    private const string Key = "wishlist";
    private const int MaxItems = 100;
    private static readonly string[] Marketplaces = ["tiki.vn", "lazada.vn", "tiktok.com"];

    private List<WishlistItem>? _items;
    private ISession Session => accessor.HttpContext!.Session;
    private List<WishlistItem> Items => _items ??= Session.GetJson<List<WishlistItem>>(Key) ?? [];

    public IReadOnlyList<WishlistItem> GetItems() => Items;

    public bool Contains(string url) => Items.Any(item => item.Url == url);

    public WishlistToggleResult Toggle(WishlistInput input)
    {
        // Dữ liệu đến từ trình duyệt nên chỉ nhận liên kết HTTPS của các sàn được hỗ trợ.
        if (SearchJson.Https(input.Url, Marketplaces) is not { } url)
            return WishlistToggleResult.InvalidProduct;

        if (Contains(url))
        {
            Remove(url);
            return WishlistToggleResult.Removed;
        }

        if (Items.Count >= MaxItems)
            return WishlistToggleResult.Full;

        Items.Add(new WishlistItem(input.Name.Trim(), input.Price, url,
            SearchJson.Https(input.ImageUrl), input.Platform.Trim(), DateTime.UtcNow));
        Session.SetJson(Key, Items);
        return WishlistToggleResult.Added;
    }

    public void Remove(string url)
    {
        if (Items.RemoveAll(item => item.Url == url) > 0)
            Session.SetJson(Key, Items);
    }
}
