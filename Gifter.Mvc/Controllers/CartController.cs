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
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CartController(GifterContext db, AiCartService cart, OrderService orders) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        await HttpContext.Session.LoadAsync(ct);
        return View(await orders.GetLinesAsync(cart.Get(id), ct));
    }

    [HttpPost]
    public async Task<IActionResult> Add(int packageId, CancellationToken ct)
    {
        var isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";
        IActionResult AddError(string message)
        {
            if (isAjax)
            {
                return BadRequest(new { success = false, message });
            }
            return Error(message, "Pricing");
        }
        if (CurrentUser.GetId(User) is not int id)
            return Challenge();
        if (!ModelState.IsValid || packageId <= 0)
            return AddError("Gói AI không hợp lệ.");
        if (!await IsPurchasableAsync(packageId, ct))
            return AddError("Gói AI này hiện không khả dụng.");

        await HttpContext.Session.LoadAsync(ct);

        var items = cart.Get(id);
        if (!items.ContainsKey(packageId) && items.Count >= AiCartService.MaxDistinctPackages)
        {
            return AddError("Giỏ hàng đã đạt giới hạn 20 loại gói.");
        }

        var quantity = items.GetValueOrDefault(packageId);

        if (quantity >= AiCartService.MaxQuantity)
        {
            return AddError("Bạn chỉ có thể chọn tối đa 10 đơn vị của mỗi gói.");
        }
        cart.Set(id, packageId, quantity + 1);
        await HttpContext.Session.CommitAsync(ct);

        if (isAjax)
        {
            return Json(new { success = true, message = "Đã thêm gói AI vào giỏ hàng.", cartCount = cart.Count(id) });
        }
        
        // Dự phòng trong trường hợp JavaScript không hoạt động.
        TempData["CartSuccess"] = "Đã thêm gói AI vào giỏ hàng.";

        return RedirectToAction("Index", "Pricing");
    }

    [HttpPost]
    public async Task<IActionResult> Update(int packageId, int? quantity, CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        await HttpContext.Session.LoadAsync(ct);
        if (!ModelState.IsValid || packageId <= 0 ||
            quantity is null || quantity < 0 || quantity > AiCartService.MaxQuantity)
            return Error("Số lượng phải là số nguyên từ 0 đến 10.");
        if (!cart.Get(id).ContainsKey(packageId))
            return Error("Gói này không còn trong giỏ hàng.");

        // 0 vẫn được hỗ trợ để tương thích với phiên bản giỏ trước.
        if (quantity == 0)
        {
            cart.Remove(id, packageId);
            TempData["CartSuccess"] = "Đã xóa gói khỏi giỏ hàng.";
        }
        else
        {
            if (!await IsPurchasableAsync(packageId, ct))
                return Error("Gói không còn khả dụng. Vui lòng xóa gói khỏi giỏ.");
            cart.Set(id, packageId, quantity.Value);
            TempData["CartSuccess"] = "Đã cập nhật số lượng.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Remove(int packageId, CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        if (!ModelState.IsValid || packageId <= 0) return BadRequest();
        await HttpContext.Session.LoadAsync(ct);
        cart.Remove(id, packageId);
        TempData["CartSuccess"] = "Đã xóa gói khỏi giỏ hàng.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Clear(CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        await HttpContext.Session.LoadAsync(ct);
        cart.Clear(id);
        TempData["CartSuccess"] = "Đã xóa toàn bộ giỏ hàng.";
        return RedirectToAction(nameof(Index));
    }

    private Task<bool> IsPurchasableAsync(int packageId, CancellationToken ct) =>
        db.AiPackages.AnyAsync(p => p.Id == packageId && p.IsActive &&
            p.Price > 0 && p.Credits > 0, ct);

    private IActionResult Error(string message, string controller = "Cart")
    {
        // Dùng cùng một key để Pricing và Cart đều hiển thị lỗi.
        TempData["CartError"] = message;
        return RedirectToAction("Index", controller);
    }
}
