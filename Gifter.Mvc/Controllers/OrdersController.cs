using Gifter.Mvc.Data;
using Gifter.Mvc.Helpers;
using Gifter.Mvc.Models;
using Gifter.Mvc.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Controllers;

[Authorize(Roles = Roles.Customer)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OrdersController(GifterContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct, int page = 1)
    {
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        page = Math.Clamp(page, 1, 10000);
        const int size = 20;
        ViewBag.Page = page;
        var rows = await db.Orders.AsNoTracking().Where(o => o.UserId == id)
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Skip((page - 1) * size).Take(size + 1).ToListAsync(ct);
        ViewBag.HasNext = rows.Count > size;
        return View(rows.Take(size).ToList());
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int userId) return Challenge();
        var order = await db.Orders.AsNoTracking().Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id && o.UserId == userId, ct);
        return order is null ? NotFound() : View(order);
    }
    [HttpGet]
    public async Task<IActionResult> Track(string? code, CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        if (string.IsNullOrWhiteSpace(code)) return View();
        var orderId = await db.Orders.AsNoTracking().Where(o => o.UserId == id &&
                o.Code == code.Trim().ToUpperInvariant()).Select(o => (int?)o.Id).FirstOrDefaultAsync(ct);
        if (orderId is int found) return RedirectToAction(nameof(Details), new { id = found });
        ViewBag.Error = "Không tìm thấy đơn của bạn.";
        return View();
    }
    [HttpGet]
    public async Task<IActionResult> Usage(CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        var rights = await db.UserAiEntitlements.AsNoTracking().Include(e => e.OrderItem)
            .Where(e => e.UserId == id).OrderByDescending(e => e.ActivatedAt).ToListAsync(ct);
        var logs = await db.AiUsageLogs.AsNoTracking().Where(l => l.UserId == id)
            .OrderByDescending(l => l.UpdatedAt).Take(50).ToListAsync(ct);
        return View(new AiUsageViewModel(rights, logs));
    }
}
