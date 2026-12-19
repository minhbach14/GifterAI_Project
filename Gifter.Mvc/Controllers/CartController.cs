using Gifter.Mvc.Services;
using Gifter.Mvc.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace Gifter.Mvc.Controllers;

[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CartController(ICartService cart) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(new CartViewModel(await cart.GetItemsAsync(ct)));

    [HttpPost]
    public async Task<IActionResult> Add(int packageId, CancellationToken ct)
    {
        var name = await cart.AddAsync(packageId, ct);
        TempData["CartMessage"] = name is null ? "Gói này hiện không còn bán." : $"Đã thêm {name} vào giỏ.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public IActionResult Update(int packageId, int quantity)
    {
        if (ModelState.IsValid)
            cart.SetQuantity(packageId, quantity);
        else
            TempData["CartMessage"] = "Số lượng chưa hợp lệ.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public IActionResult Remove(int packageId)
    {
        cart.SetQuantity(packageId, 0);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public IActionResult Clear()
    {
        cart.Clear();
        return RedirectToAction(nameof(Index));
    }
}
