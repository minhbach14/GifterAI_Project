using Gifter.Mvc.Helpers;
using Gifter.Mvc.Models;
using Gifter.Mvc.Services;
using Microsoft.AspNetCore.Mvc;

namespace Gifter.Mvc.ViewComponents;

public sealed class WishlistSummaryViewComponent(WishlistService wishlist) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        if (!HttpContext.User.IsInRole(Roles.Customer) ||
            CurrentUser.GetId(HttpContext.User) is not int id)
            return Content(string.Empty);
        await HttpContext.Session.LoadAsync(HttpContext.RequestAborted);
        return View(wishlist.Count(id));
    }
}
