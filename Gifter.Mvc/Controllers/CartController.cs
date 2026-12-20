using Gifter.Mvc.Data;
using Gifter.Mvc.Helpers;
using Gifter.Mvc.Models;
using Gifter.Mvc.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Controllers;

[Authorize(Roles = Roles.Customer)]
[AutoValidateAntiforgeryToken]
public sealed class CartController(GifterContext db, AiCartService cart, OrderService orders) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        return View(await orders.GetLinesAsync(cart.Get(id), ct));
    }
    [HttpPost]
    public async Task<IActionResult> Add(int packageId, CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        if (!await db.AiPackages.AnyAsync(p => p.Id == packageId && p.IsActive && p.Price > 0 && p.Credits > 0, ct))
            return NotFound();
        var items = cart.Get(id);
        if (items.Count >= 20 && !items.ContainsKey(packageId)) return BadRequest("Giỏ hàng quá lớn.");
        cart.Set(id, packageId, Math.Min(items.GetValueOrDefault(packageId) + 1, 10));
        return RedirectToAction(nameof(Index));
    }
    [HttpPost]
    public IActionResult Update(int packageId, int quantity)
    {
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        if (!ModelState.IsValid || !cart.Get(id).ContainsKey(packageId) || quantity < 0 || quantity > 10)
            return BadRequest("Dòng giỏ hoặc số lượng không hợp lệ.");
        cart.Set(id, packageId, quantity);
        return RedirectToAction(nameof(Index));
    }
}
