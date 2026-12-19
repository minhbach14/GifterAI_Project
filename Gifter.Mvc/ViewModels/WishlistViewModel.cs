using Gifter.Mvc.Models;

namespace Gifter.Mvc.ViewModels;

public sealed record WishlistViewModel(IReadOnlyList<WishlistItem> Items, string? SortBy)
{
    // Chỉ so sánh khi có ít nhất hai món có giá.
    public int? LowestPrice => Items.Count(item => item.Price is not null) > 1 ? Items.Min(item => item.Price) : null;
}
