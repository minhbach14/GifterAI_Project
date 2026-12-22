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
[Route("Payment")]
public sealed class PaymentController(GifterContext db, VnPayPaymentService payments) : Controller
{
    [HttpPost("Start")]
    public async Task<IActionResult> Start(int orderId, CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int userId) return Challenge();
        var result = await payments.StartAsync(userId, orderId, HttpContext.Connection.RemoteIpAddress?.MapToIPv4().ToString() ?? "127.0.0.1", ct);
        if (result.Url is not null) return Redirect(result.Url);
        TempData["PaymentMessage"] = result.Error;
        return RedirectToAction(nameof(Result), new { orderId });
    }

    [AllowAnonymous, HttpGet("Ipn")]
    public async Task<IActionResult> Ipn(CancellationToken ct)
    {
        var code = await payments.ReceiveIpnAsync(VnPayProtocol.ReadQuery(Request.Query), ct);
        return Json(new Dictionary<string,string> { ["RspCode"] = code, ["Message"] = code switch
        {
            "00" => "Confirm Success", "01" => "Order not found", "02" => "Order already confirmed",
            "04" => "Invalid amount", "97" => "Invalid signature", _ => "Unknown error"
        }});
    }

    [AllowAnonymous, HttpGet("Return")]
    public IActionResult Return()
    {
        var values = VnPayProtocol.ReadQuery(Request.Query);
        var reference = values?.GetValueOrDefault("vnp_TxnRef");
        var origin = payments.LocalOrigin;
        if (origin is null || !payments.ValidSignature(values) || !Guid.TryParseExact(reference, "N", out _))
            return BadRequest("Không xác minh được kết quả VNPAY. Hãy mở lịch sử đơn hàng trên Gifter.");
        // Browser return is informational only. Only verified IPN/QueryDR settles.
        return Redirect(origin + "/Payment/Result?reference=" + Uri.EscapeDataString(reference!));
    }

    [HttpGet("Result")]
    public async Task<IActionResult> Result(int? orderId, string? reference, CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int userId) return Challenge();
        if (reference is not null)
            orderId = await db.PaymentTransactions.Where(p => p.Reference == reference && p.Order.UserId == userId)
                .Select(p => (int?)p.OrderId).FirstOrDefaultAsync(ct);
        if (orderId is null) return NotFound();
        var order = await db.Orders.AsNoTracking().Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId, ct);
        if (order is null) return NotFound();
        ViewBag.Attempts = await db.PaymentTransactions.AsNoTracking().Where(p => p.OrderId == order.Id).OrderByDescending(p => p.Id).ToListAsync(ct);
        return View(order);
    }
}
