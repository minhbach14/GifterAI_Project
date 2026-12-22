using System.Globalization;
using Gifter.Mvc.Data;
using Gifter.Mvc.Models;
using Gifter.Mvc.Options;
using Gifter.Mvc.ViewModels.Payment;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Hosting;

namespace Gifter.Mvc.Services;

// Local demonstration only. No real payment gateway or card data.
public sealed class GifterPayService(GifterContext db, PaymentSigner signer,
    IOptions<PaymentOptions> options, IWebHostEnvironment env)
{
    private const string Provider = "GIFTERPAY";
    private const string Currency = "VND";
    private PaymentOptions Settings => options.Value;

    public bool Enabled => env.IsDevelopment() && Settings.Enabled && signer.IsConfigured &&
        Settings.MerchantId == "GIFTER" && Settings.Currency == Currency &&
        Settings.ExpiryMinutes is >= 1 and <= 60;

    private static long Unix(DateTime utc) =>
        new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeSeconds();
    private static bool IsLocal(PaymentTransaction p) =>
        p.MerchantCode == Provider && p.Reference.StartsWith("GP", StringComparison.Ordinal);
    private long Expires(PaymentTransaction p) => Unix(p.CreatedAt.AddMinutes(Settings.ExpiryMinutes));

    private PaymentRequest BuildRequest(PaymentTransaction p)
    {
        var request = new PaymentRequest
        {
            MerchantId = Settings.MerchantId, OrderId = p.OrderId, TransactionRef = p.Reference,
            Amount = p.Amount, Currency = Currency, ExpiresAt = Expires(p)
        };
        request.Signature = signer.Sign(request.GetSigningData());
        return request;
    }

    // Same pending request can be resumed. Only expired local attempts can be retired automatically.
    public async Task<PaymentStartResult> StartAsync(int userId, int orderId, CancellationToken ct)
    {
        if (!Enabled) return new(null, "GifterPay chưa được bật hoặc thiếu Payment:Secret (Development).");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.Id == orderId && o.UserId == userId, ct);
        if (order is null || order.Status != OrderStatus.Pending || order.PaymentStatus != PaymentStatus.Unpaid ||
            order.PaymentEnvironment != PaymentEnvironment.Sandbox || order.Total <= 0)
            return new(null, "Đơn không đủ điều kiện thanh toán mô phỏng.");

        var open = await db.PaymentTransactions.Where(p => p.OrderId == orderId &&
            (p.Status == TransactionStatus.Pending || p.Status == TransactionStatus.Review ||
             p.Status == TransactionStatus.DuplicatePaid)).ToListAsync(ct);
        if (open.Any(p => !IsLocal(p) || p.Status != TransactionStatus.Pending))
            return new(null, "Có giao dịch cũ cần đối soát. Không tự chuyển trạng thái hoặc cấp Credits.");

        var now = DateTime.UtcNow;
        var active = open.SingleOrDefault();
        if (active is not null)
        {
            if (active.Amount != order.Total) return new(null, "Số tiền đã thay đổi; cần kiểm tra đơn.");
            if (Unix(now) < Expires(active))
            {
                var signed = BuildRequest(active);
                await tx.CommitAsync(ct);
                return new(signed);
            }
            active.Status = TransactionStatus.Cancelled;
            active.ResponseCode = "EXPIRED";
            active.GatewayStatus = "EXPIRED";
            active.Note = "Yêu cầu GifterPay hết hạn.";
            active.UpdatedAt = now;
            // Persist retirement before inserting another pending attempt (unique filtered index).
            await db.SaveChangesAsync(ct);
        }
        var p = new PaymentTransaction
        {
            OrderId = order.Id, Reference = "GP" + Guid.NewGuid().ToString("N")[..30],
            MerchantCode = Provider, Amount = order.Total, Status = TransactionStatus.Pending,
            CreatedAt = now, UpdatedAt = now,
            GatewayCreatedDate = now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)
        };
        db.PaymentTransactions.Add(p);
        await db.SaveChangesAsync(ct);
        var request = BuildRequest(p);
        await tx.CommitAsync(ct);
        return new(request);
    }

    private bool ValidRequest(PaymentRequest request, PaymentTransaction p, int userId)
    {
        return Enabled && IsLocal(p) && p.Order.UserId == userId &&
            p.Order.PaymentEnvironment == PaymentEnvironment.Sandbox &&
            p.Order.Status == OrderStatus.Pending && p.Order.PaymentStatus == PaymentStatus.Unpaid &&
            p.Status == TransactionStatus.Pending &&
            request.MerchantId == Settings.MerchantId && request.Currency == Currency &&
            request.OrderId == p.OrderId && request.TransactionRef == p.Reference &&
            request.Amount > 0 && request.Amount == p.Amount && p.Amount == p.Order.Total &&
            request.ExpiresAt == Expires(p) && Unix(DateTime.UtcNow) < request.ExpiresAt &&
            signer.Verify(request.GetSigningData(), request.Signature);
    }

    // GET validates, never writes payment state.
    public async Task<GifterPayViewModel?> ValidateRequestAsync(int userId, PaymentRequest request, CancellationToken ct)
    {
        if (!Enabled || string.IsNullOrWhiteSpace(request.TransactionRef) || request.TransactionRef.Length != 32) return null;
        var p = await db.PaymentTransactions.AsNoTracking().Include(x => x.Order).ThenInclude(o => o.Items)
            .SingleOrDefaultAsync(x => x.Reference == request.TransactionRef && x.Order.UserId == userId, ct);
        return p is not null && ValidRequest(request, p, userId) ? new(request, p.Order) : null;
    }

    // Only the authenticated owner's antiforgery-protected POST may simulate an outcome.
    // The simulated gateway signs the result on the server, then merchant logic verifies it.
    public async Task<PaymentProcessResult> SimulateAsync(int userId, PaymentRequest request, string outcome, CancellationToken ct)
    {
        if (!Enabled || outcome is not ("SUCCESS" or "FAILED" or "CANCELLED") ||
            string.IsNullOrWhiteSpace(request.TransactionRef) || request.TransactionRef.Length != 32)
            return new(false, "Yêu cầu mô phỏng không hợp lệ.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var p = await db.PaymentTransactions.Include(x => x.Order).ThenInclude(o => o.Items)
            .SingleOrDefaultAsync(x => x.Reference == request.TransactionRef && x.Order.UserId == userId, ct);
        if (p is null || !ValidRequest(request, p, userId))
            return new(false, "Yêu cầu sai chữ ký, hết hạn hoặc đã được xử lý. Không cấp lượt AI.");

        var result = new PaymentResult
        {
            MerchantId = request.MerchantId, OrderId = p.OrderId, TransactionRef = p.Reference,
            Amount = p.Amount, Currency = Currency, Status = outcome, OccurredAt = Unix(DateTime.UtcNow)
        };
        result.Signature = signer.Sign(result.GetSigningData());
        var applied = await ApplyResultAsync(userId, p, result, ct);
        if (!applied.Accepted) return applied;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return applied;
    }

    // Merchant side: internal callback, not an exposed endpoint that accepts arbitrary results.
    // Called inside the same database transaction as the simulation.
    private async Task<PaymentProcessResult> ApplyResultAsync(int userId, PaymentTransaction p, PaymentResult result, CancellationToken ct)
    {
        if (!Enabled || !IsLocal(p) || p.Order.UserId != userId ||
            p.Order.PaymentEnvironment != PaymentEnvironment.Sandbox ||
            p.Order.Status != OrderStatus.Pending || p.Order.PaymentStatus != PaymentStatus.Unpaid ||
            p.Status != TransactionStatus.Pending ||
            result.MerchantId != Settings.MerchantId || result.Currency != Currency ||
            result.OrderId != p.OrderId || result.TransactionRef != p.Reference ||
            result.Amount != p.Amount || result.Amount != p.Order.Total || result.Amount <= 0 ||
            result.OccurredAt < Unix(p.CreatedAt) || result.OccurredAt >= Expires(p) ||
            result.OccurredAt > Unix(DateTime.UtcNow) ||
            result.Status is not ("SUCCESS" or "FAILED" or "CANCELLED") ||
            !signer.Verify(result.GetSigningData(), result.Signature))
            return new(false, "Kết quả thanh toán không hợp lệ.");

        var now = DateTime.UtcNow;
        p.UpdatedAt = now;
        p.ResponseCode = result.Status;
        p.GatewayStatus = result.Status;
        p.Note = "GifterPay: giao dịch mô phỏng, không phát sinh tiền thật.";

        if (result.Status != "SUCCESS")
        {
            p.Status = result.Status == "FAILED" ? TransactionStatus.Failed : TransactionStatus.Cancelled;
            return new(true, result.Status == "FAILED" ? "Thanh toán mô phỏng thất bại." : "Đã hủy giao dịch mô phỏng.");
        }

        if (p.Order.Items.Count == 0) return new(false, "Đơn không có dòng hàng.");
        // Atomic conditional update plus unique OrderItemId entitlement constraint prevents double credits.
        var changed = await db.Orders.Where(o => o.Id == p.OrderId && o.UserId == userId &&
            o.PaymentEnvironment == PaymentEnvironment.Sandbox && o.Status == OrderStatus.Pending &&
            o.PaymentStatus == PaymentStatus.Unpaid && o.Total == result.Amount)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Completed)
                .SetProperty(o => o.PaymentStatus, PaymentStatus.Paid)
                .SetProperty(o => o.PaidAt, (DateTime?)now), ct);
        if (changed != 1) return new(false, "Đơn đã được xử lý hoặc không còn hợp lệ.");

        foreach (var item in p.Order.Items)
        {
            var credits = checked(item.CreditsPerPackage * item.Quantity);
            db.UserAiEntitlements.Add(new UserAiEntitlement
            {
                UserId = userId, OrderItemId = item.Id, TotalCredits = credits, RemainingCredits = credits,
                ActivatedAt = now, ExpiresAt = item.DurationDays is int days ? now.AddDays(days) : null
            });
        }
        p.GatewayTransactionId = p.Reference; // local unique ID, not a bank transaction ID
        p.PaidAt = now;
        p.Status = TransactionStatus.Succeeded;
        return new(true, "Thanh toán mô phỏng thành công. Đã cấp lượt AI.");
    }
}
