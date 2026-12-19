using Gifter.Mvc.Services;
using Microsoft.AspNetCore.Mvc;

namespace Gifter.Mvc.ViewComponents;

public sealed class CartBadgeViewComponent(ICartService cart) : ViewComponent
{
    public IViewComponentResult Invoke() => View(cart.Count);
}
