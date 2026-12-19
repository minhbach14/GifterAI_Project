using Gifter.Mvc.Services;
using Microsoft.AspNetCore.Mvc;

namespace Gifter.Mvc.ViewComponents;

public sealed class WishlistBadgeViewComponent(IWishlistService wishlist) : ViewComponent
{
    public IViewComponentResult Invoke() => View(wishlist.GetItems().Count);
}
