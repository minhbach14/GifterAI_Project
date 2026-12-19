namespace Gifter.Mvc.Models;

// Url là khóa của món quà trong danh sách. Price null khi AI chỉ gợi ý ý tưởng, chưa có sản phẩm cụ thể.
public sealed record WishlistItem(string Name, int? Price, string Url, string? ImageUrl, string Platform, DateTime SavedAt);
