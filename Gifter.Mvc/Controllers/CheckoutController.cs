using Gifter.Mvc.Data;
using Gifter.Mvc.Helpers;
using Gifter.Mvc.Models;
using Gifter.Mvc.Services;
using Gifter.Mvc.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Controllers;

[Authorize(Roles = Roles.Customer)]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CheckoutController(GifterContext db, AiCartService cart, OrderService orders, GifterPayService payments) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        await HttpContext.Session.LoadAsync(ct);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return Challenge();
        var lines = await orders.GetLinesAsync(cart.Get(id), ct);
        if (lines.Count == 0 || lines.Any(l => !l.IsAvailable))
            return RedirectToAction("Index", "Cart");
        // Quay lại checkout của cùng giỏ: tiếp tục đơn đang chờ thay vì tạo đơn mới.
        if (cart.CheckoutOrderId(id) is int linkedOrderId &&
            !await db.Orders.AnyAsync(o => o.Id == linkedOrderId && o.UserId == id &&
                o.Status == OrderStatus.Pending && o.PaymentStatus == PaymentStatus.Unpaid, ct))
            cart.ResetCheckout(id);

        var fingerprint = CheckoutViewModel.Fingerprint(lines);
        return View(new CheckoutViewModel
        {
            CustomerName = user.FullName, Email = user.Email, Lines = lines,
            CheckoutToken = cart.GetOrCreateCheckoutToken(id, fingerprint),
            QuoteFingerprint = fingerprint
        });
    }
    [HttpPost]
    public async Task<IActionResult> Index(CheckoutViewModel vm, CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        await HttpContext.Session.LoadAsync(ct);
        var items = cart.Get(id);
        // Chặn form cũ của giỏ đã sửa/xóa hoặc session đã hết hạn.
        if (!cart.IsCurrentCheckout(id, vm.CheckoutToken))
            return RedirectToAction(nameof(Index));
        vm.Lines = await orders.GetLinesAsync(items, ct);
        if (!ModelState.IsValid) return View(vm);
        var result = await orders.PlaceOrderAsync(id, vm, items, ct);
        if (result.Order is null)
        {
            ModelState.AddModelError("", result.Error ?? "Không thể tạo đơn.");
            vm.QuoteFingerprint = CheckoutViewModel.Fingerprint(vm.Lines);
            vm.CheckoutToken = cart.GetOrCreateCheckoutToken(id, vm.QuoteFingerprint);
            ModelState.Remove(nameof(vm.QuoteFingerprint));
            ModelState.Remove(nameof(vm.CheckoutToken));
            return View(vm);
        }
        // Giữ nguyên giỏ trong suốt thời gian thanh toán; nhớ đơn tương ứng.
        cart.LinkOrder(id, vm.CheckoutToken, result.Order.Id);
        await HttpContext.Session.CommitAsync(ct);
        var payment = await payments.StartAsync(id, result.Order.Id, ct);
        if (payment.Request is not null) return RedirectToAction("Index", "GifterPay", payment.Request);
        TempData["PaymentMessage"] = payment.Error;
        return RedirectToAction("Result", "Payment", new { orderId = result.Order.Id });
    }
    [HttpGet]
    public async Task<IActionResult> Success(string code, CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        var order = await db.Orders.AsNoTracking().Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.UserId == id && o.Code == code, ct);
        return order is null ? NotFound() : View(order);
    }
}
