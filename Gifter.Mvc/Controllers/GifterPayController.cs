using Gifter.Mvc.Helpers;
using Gifter.Mvc.Models;
using Gifter.Mvc.Services;
using Gifter.Mvc.ViewModels.Payment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gifter.Mvc.Controllers;

[Authorize(Roles = Roles.Customer)]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("GifterPay")]
public sealed class GifterPayController(GifterPayService payments, AiCartService cart) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(PaymentRequest request, CancellationToken ct)
    {
        if (!payments.Enabled) return NotFound();
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        if (!ModelState.IsValid) return BadRequest("Yêu cầu thanh toán không hợp lệ.");
        var vm = await payments.ValidateRequestAsync(id, request, ct);
        return vm is null ? BadRequest("Yêu cầu thanh toán không hợp lệ hoặc hết hạn. Hãy mở lịch sử đơn hàng để thử lại.") : View(vm);
    }

    [HttpPost("Confirm")]
    public async Task<IActionResult> Confirm(PaymentRequest request, string outcome, CancellationToken ct)
    {
        if (!payments.Enabled) return NotFound();
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        if (!ModelState.IsValid) return BadRequest("Yêu cầu thanh toán không hợp lệ.");
        var result = await payments.SimulateAsync(id, request, outcome, ct);

        // Accepted cũng có thể là FAILED/CANCELLED; chỉ SUCCESS đã commit mới xóa giỏ.
        if (result.Accepted && outcome == "SUCCESS")
        {
            await HttpContext.Session.LoadAsync(ct);
            if (cart.CompleteCheckout(id, request.OrderId))
                await HttpContext.Session.CommitAsync(ct);
        }
        TempData["PaymentMessage"] = result.Message;
        return RedirectToAction("Result", "Payment", new { orderId = request.OrderId });
    }
}
