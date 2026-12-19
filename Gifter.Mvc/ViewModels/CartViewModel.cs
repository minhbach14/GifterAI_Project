using Gifter.Mvc.Models;

namespace Gifter.Mvc.ViewModels;

public sealed record CartViewModel(IReadOnlyList<CartItem> Items)
{
    public long Total => Items.Sum(item => item.LineTotal);
    public long TotalCredits => Items.Sum(item => item.LineCredits);
}
