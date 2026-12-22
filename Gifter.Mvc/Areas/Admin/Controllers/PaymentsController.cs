using Gifter.Mvc.Data;
using Gifter.Mvc.Models;
using Gifter.Mvc.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Areas.Admin.Controllers;

[AutoValidateAntiforgeryToken]
public sealed class PaymentsController(GifterContext db, VnPayPaymentService payments) : AdminBaseController
{
    [HttpGet]
    public async Task<IActionResult> Index(int? orderId, TransactionStatus? status, int page = 1, CancellationToken ct = default)
    {
        page = Math.Clamp(page, 1, 10000);
        var q = db.PaymentTransactions.AsNoTracking().Include(p => p.Order).AsQueryable();
        if (orderId.HasValue) q = q.Where(p => p.OrderId == orderId);
        if (status.HasValue) q = q.Where(p => p.Status == status);
        var rows = await q.OrderByDescending(p => p.Id).Skip((page - 1) * 20).Take(21).ToListAsync(ct);
        ViewBag.Page = page; ViewBag.HasNext = rows.Count > 20; ViewBag.OrderId = orderId; ViewBag.Status = status;
        return View(rows.Take(20).ToList());
    }
    [HttpPost]
    public async Task<IActionResult> Reconcile(int id, CancellationToken ct)
    {
        TempData["PaymentMessage"] = await payments.ReconcileAsync(id, HttpContext.Connection.RemoteIpAddress?.MapToIPv4().ToString() ?? "127.0.0.1", ct);
        return RedirectToAction(nameof(Index));
    }
    [HttpGet]
    public async Task<IActionResult> Dashboard(int days = 30, CancellationToken ct = default)
    {
        days = days is 7 or 30 or 90 ? days : 30;
        var today = DateTime.UtcNow.AddHours(7).Date;
        var first = today.AddDays(1 - days);
        var from = first.AddHours(-7); var until = today.AddDays(1).AddHours(-7);
        var orders = db.Orders.AsNoTracking().Where(o => o.PaymentEnvironment == PaymentEnvironment.Sandbox);
        var paid = await orders.Where(o => o.Status == OrderStatus.Completed && o.PaymentStatus == PaymentStatus.Paid &&
            o.PaidAt >= from && o.PaidAt < until && db.PaymentTransactions.Any(p => p.OrderId == o.Id && p.Status == TransactionStatus.Succeeded))
            .Include(o => o.Items).ToListAsync(ct);
        var cohort = orders.Where(o => o.CreatedAt >= from && o.CreatedAt < until);
        var created = await cohort.CountAsync(ct);
        var converted = await cohort.CountAsync(o => o.PaymentStatus == PaymentStatus.Paid &&
            db.PaymentTransactions.Any(p => p.OrderId == o.Id && p.Status == TransactionStatus.Succeeded), ct);
        var attempts = db.PaymentTransactions.AsNoTracking().Where(p => p.CreatedAt >= from && p.CreatedAt < until &&
            p.Order.PaymentEnvironment == PaymentEnvironment.Sandbox);
        var grouped = await attempts.GroupBy(p => p.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        var stats = grouped.ToDictionary(g => g.Status, g => g.Count);
        var lines = paid.SelectMany(o => o.Items).ToList();
        return View(new Gifter.Mvc.ViewModels.PaymentDashboard(
            days, paid.Sum(o => o.Total), paid.Count, created, converted, paid.Select(o => o.UserId).Distinct().Count(),
            lines.Sum(i => (long)i.CreditsPerPackage * i.Quantity), stats,
            Enumerable.Range(0, days).Select(i => new Gifter.Mvc.ViewModels.PaymentDay(first.AddDays(i),
                paid.Where(o => o.PaidAt!.Value.AddHours(7).Date == first.AddDays(i)).Sum(o => o.Total))).ToList(),
            lines.GroupBy(i => new { i.AiPackageId, i.PackageName }).Select(g => new Gifter.Mvc.ViewModels.PaymentPackage(g.Key.PackageName,
                g.Sum(i => (long)i.Quantity), g.Sum(i => (long)i.CreditsPerPackage * i.Quantity), g.Sum(i => i.LineTotal)))
                .OrderByDescending(x => x.Revenue).ToList()));
    }
}
