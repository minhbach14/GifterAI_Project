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
public sealed class CheckoutController(GifterContext db, AiCartService cart, OrderService orders, VnPayPaymentService payments) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return Challenge();
        var lines = await orders.GetLinesAsync(cart.Get(id), ct);
        if (lines.Count == 0 || lines.Any(l => !l.IsAvailable))
            return RedirectToAction("Index", "Cart");
        return View(new CheckoutViewModel
        {
            CustomerName = user.FullName, Email = user.Email, Lines = lines,
            CheckoutToken = Guid.NewGuid().ToString("N"),
            QuoteFingerprint = CheckoutViewModel.Fingerprint(lines)
        });
    }
    [HttpPost]
    public async Task<IActionResult> Index(CheckoutViewModel vm, CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        var items = cart.Get(id);
        vm.Lines = await orders.GetLinesAsync(items, ct);
        if (!ModelState.IsValid) return View(vm);
        var result = await orders.PlaceOrderAsync(id, vm, items, ct);
        if (result.Order is null)
        {
            ModelState.AddModelError("", result.Error ?? "Không thể tạo đơn.");
            vm.QuoteFingerprint = CheckoutViewModel.Fingerprint(vm.Lines);
            ModelState.Remove(nameof(vm.QuoteFingerprint));
            return View(vm);
        }
        if (!result.IsReplay) cart.Clear(id);
        var payment = await payments.StartAsync(id, result.Order.Id,
            HttpContext.Connection.RemoteIpAddress?.MapToIPv4().ToString() ?? "127.0.0.1", ct);
        if (payment.Url is not null) return Redirect(payment.Url);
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
