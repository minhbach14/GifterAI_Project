using Gifter.Mvc.Data;
using Gifter.Mvc.Models;
using Gifter.Mvc.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Areas.Admin.Controllers;

[AutoValidateAntiforgeryToken]
public sealed class OrdersController(GifterContext db, OrderService orders) : AdminBaseController
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q, OrderStatus? status, CancellationToken ct, int page = 1, DateTime? from = null, DateTime? before = null, int? packageId = null)
    {
        page = Math.Clamp(page, 1, 10000);
        var query = db.Orders.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(o => o.Code.Contains(term) || o.Email.Contains(term) || o.CustomerName.Contains(term));
        }
        if (status.HasValue) query = query.Where(o => o.Status == status.Value);
        if (from is DateTime start) query = query.Where(o => o.CreatedAt >= start.Date);
        if (before is DateTime end) query = query.Where(o => o.CreatedAt < end.Date);
        if (packageId is int package) query = query.Where(o => o.Items.Any(i => i.AiPackageId == package));
        ViewBag.From = from?.ToString("yyyy-MM-dd"); ViewBag.Before = before?.ToString("yyyy-MM-dd");
        ViewBag.PackageId = packageId;
        ViewBag.Packages = await db.AiPackages.AsNoTracking().OrderBy(p => p.Name).ToListAsync(ct);
        ViewBag.Query = q; ViewBag.Status = status; ViewBag.Page = page;
        var rows = await query.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Skip((page - 1) * 20).Take(21).ToListAsync(ct);
        ViewBag.HasNext = rows.Count > 20;
        return View(rows.Take(20).ToList());
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking().Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == id, ct);
        return order is null ? NotFound() : View(order);
    }
    [HttpPost]
    public async Task<IActionResult> ConfirmDemoPayment(int id, CancellationToken ct)
    {
        var success = await orders.ConfirmDemoPaymentAsync(id, ct);
        TempData[success ? "Success" : "Error"] = success
            ? "Đã xác nhận thanh toán mô phỏng và cấp lượt AI."
            : "Đơn không còn chờ thanh toán hoặc chế độ demo chưa được bật.";
        return RedirectToAction(nameof(Details), new { id });
    }
    [HttpPost]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        var success = await orders.CancelAsync(id, ct);
        TempData[success ? "Success" : "Error"] = success ? "Đã hủy đơn." : "Chỉ hủy được đơn chưa thanh toán.";
        return RedirectToAction(nameof(Details), new { id });
    }
}
