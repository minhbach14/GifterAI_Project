namespace Gifter.Mvc.Models;

// Chỉ lưu bản chụp thông tin sản phẩm bên ngoài, không phải giá thanh toán.
public sealed record WishlistItem(string Key, string Platform, string Name, int Price,
    string Url, string? ImageUrl, DateTimeOffset SavedAt);

public sealed class WishlistChange
{
    public string? Platform { get; set; }
    public string? Name { get; set; }
    public int Price { get; set; }
    public string? Url { get; set; }
    public string? ImageUrl { get; set; }
    public bool? Saved { get; set; }
}
