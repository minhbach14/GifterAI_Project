using Gifter.Mvc.Data;
using Gifter.Mvc.Models;
using Gifter.Mvc.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Services;

public sealed record PlaceOrderResult(Order? Order, string? Error, bool IsReplay = false);

public sealed class OrderService(GifterContext db, IConfiguration config, IWebHostEnvironment env)
{
    public async Task<List<CartLine>> GetLinesAsync(Dictionary<int, int> cart, CancellationToken ct)
    {
        var ids = cart.Keys.ToArray();
        var packages = await db.AiPackages.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync(ct);
        return cart.Select(kv =>
        {
            var p = packages.FirstOrDefault(x => x.Id == kv.Key);
            return new CartLine(kv.Key, p?.Name ?? "Gói không tồn tại",
                p?.Price ?? 0, p?.Credits ?? 0, kv.Value, p?.DurationDays,
                p is { IsActive: true, Price: > 0, Credits: > 0 } && kv.Value is >= 1 and <= 10);
        }).ToList();
    }

    public async Task<PlaceOrderResult> PlaceOrderAsync(int userId, CheckoutViewModel vm,
        Dictionary<int, int> cart, CancellationToken ct)
    {
        if (!Guid.TryParseExact(vm.CheckoutToken, "N", out _))
            return new(null, "Phiên checkout không hợp lệ.");
        // Transaction ngắn: không gọi cổng thanh toán hoặc Gemini ở đây.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var existing = await db.Orders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.UserId == userId && o.CheckoutToken == vm.CheckoutToken, ct);
        if (existing is not null) return new(existing, null, true);
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.Role == Roles.Customer, ct))
            return new(null, "Tài khoản không hợp lệ.");
        if (cart.Count == 0 || cart.Count > 20) return new(null, "Giỏ hàng trống hoặc quá lớn.");
        var lines = await GetLinesAsync(cart, ct);
        if (lines.Any(l => !l.IsAvailable))
            return new(null, "Gói không còn được bán hoặc số lượng không hợp lệ. Hãy cập nhật giỏ.");
        if (vm.QuoteFingerprint != CheckoutViewModel.Fingerprint(lines))
            return new(null, "Giỏ hàng hoặc giá đã thay đổi. Hãy xem lại và xác nhận lần nữa.");
        var order = new Order
        {
            Code = $"GF-{Guid.NewGuid():N}".ToUpperInvariant(),
            UserId = userId, CheckoutToken = vm.CheckoutToken,
            CustomerName = vm.CustomerName.Trim(), Email = vm.Email.Trim(),
            CreatedAt = DateTime.UtcNow,
            Items = lines.Select(l => new OrderItem
            {
                AiPackageId = l.PackageId, PackageName = l.Name, UnitPrice = l.Price,
                Quantity = l.Quantity, CreditsPerPackage = l.Credits, DurationDays = l.DurationDays
            }).ToList(),
            Total = lines.Sum(l => l.Total)
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(order, null);
    }

    // Chỉ dùng cho demo khi Admin đã xác minh thanh toán. Không phải webhook thật.
    public async Task<bool> ConfirmDemoPaymentAsync(int orderId, CancellationToken ct)
    {
        if (!env.IsDevelopment() || !config.GetValue<bool>("Orders:AllowDemoConfirmation")) return false;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var now = DateTime.UtcNow;
        var changed = await db.Orders.Where(o => o.Id == orderId &&
                o.Status == OrderStatus.Pending && o.PaymentStatus == PaymentStatus.Unpaid)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.PaymentStatus, PaymentStatus.Paid)
                .SetProperty(o => o.Status, OrderStatus.Completed)
                .SetProperty(o => o.PaidAt, now), ct);
        if (changed != 1) return false;
        var order = await db.Orders.AsNoTracking().Include(o => o.Items)
            .SingleAsync(o => o.Id == orderId, ct);
        foreach (var item in order.Items)
        {
            var credits = checked(item.CreditsPerPackage * item.Quantity);
            db.UserAiEntitlements.Add(new UserAiEntitlement
            {
                UserId = order.UserId, OrderItemId = item.Id,
                TotalCredits = credits, RemainingCredits = credits,
                ActivatedAt = now, ExpiresAt = item.DurationDays is int days ? now.AddDays(days) : null
            });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<bool> CancelAsync(int id, CancellationToken ct)
        => await db.Orders.Where(o => o.Id == id && o.Status == OrderStatus.Pending &&
                o.PaymentStatus == PaymentStatus.Unpaid)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Cancelled), ct) == 1;
}
