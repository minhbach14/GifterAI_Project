using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Gifter.Mvc.Data;
using Gifter.Mvc.Models;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Services;

public sealed record PaymentStart(string? Reference, string? Url, string? Error);
public sealed class VnPayPaymentService(GifterContext db, IConfiguration config, IWebHostEnvironment env,
    IHttpClientFactory clients, ILogger<VnPayPaymentService> logger)
{
    private string Merchant => config["VnPay:TmnCode"]?.Trim() ?? "";
    private string Secret => config["VnPay:HashSecret"]?.Trim() ?? "";
    private string ReturnUrl => config["VnPay:ReturnUrl"] ?? "";
    public bool Enabled => env.IsDevelopment() && config.GetValue<bool>("VnPay:Enabled") &&
        Merchant.Length > 0 && Secret.Length > 0 && Uri.TryCreate(ReturnUrl, UriKind.Absolute, out var uri) &&
        uri.Scheme == "https" && uri.AbsolutePath == "/Payment/Return" && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment);
    public string? LocalOrigin
    {
        get
        {
            var value = config["VnPay:LocalOrigin"];
            return Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.IsLoopback &&
                (uri.Scheme == "http" || uri.Scheme == "https") && uri.AbsolutePath == "/" &&
                string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment) && string.IsNullOrEmpty(uri.UserInfo)
                ? uri.GetLeftPart(UriPartial.Authority) : null;
        }
    }
    public bool ValidSignature(Dictionary<string,string>? values) => Enabled && values is not null &&
        VnPayProtocol.Verify(Secret, VnPayProtocol.Canonical(values), values.GetValueOrDefault("vnp_SecureHash")) &&
        values.GetValueOrDefault("vnp_TmnCode") == Merchant;

    public async Task<PaymentStart> StartAsync(int userId, int orderId, string ip, CancellationToken ct)
    {
        if (!Enabled || LocalOrigin is null) return new(null, null, "VNPAY Sandbox chưa được cấu hình.");
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.Id == orderId && o.UserId == userId, ct);
        if (order is null || order.Status != OrderStatus.Pending || order.PaymentStatus != PaymentStatus.Unpaid ||
            order.PaymentEnvironment != PaymentEnvironment.Sandbox || order.Total <= 0 || order.Total > 9999999999L)
            return new(null, null, "Đơn không đủ điều kiện thanh toán Sandbox.");
        var active = await db.PaymentTransactions.AsNoTracking().Where(p => p.OrderId == orderId &&
            (p.Status == TransactionStatus.Pending || p.Status == TransactionStatus.Review || p.Status == TransactionStatus.DuplicatePaid))
            .OrderByDescending(p => p.Id).FirstOrDefaultAsync(ct);
        if (active is not null) return new(active.Reference, null, "Đang chờ xác minh giao dịch trước. Không thanh toán lần nữa.");
        var now = DateTime.UtcNow;
        var payment = new PaymentTransaction
        {
            OrderId = orderId, Reference = Guid.NewGuid().ToString("N"), MerchantCode = Merchant,
            Amount = order.Total, CreatedAt = now, UpdatedAt = now, GatewayCreatedDate = VnPayProtocol.VietnamTime(now)
        };
        var values = new Dictionary<string,string>
        {
            ["vnp_Version"]="2.1.0", ["vnp_Command"]="pay", ["vnp_TmnCode"]=Merchant,
            ["vnp_Amount"]=(order.Total * 100).ToString(CultureInfo.InvariantCulture), ["vnp_CurrCode"]="VND",
            ["vnp_TxnRef"]=payment.Reference, ["vnp_OrderInfo"]="Gifter AI " + order.Code,
            ["vnp_OrderType"]="other", ["vnp_Locale"]="vn", ["vnp_ReturnUrl"]=ReturnUrl,
            ["vnp_IpAddr"]=ip, ["vnp_CreateDate"]=payment.GatewayCreatedDate,
            ["vnp_ExpireDate"]=VnPayProtocol.VietnamTime(now.AddMinutes(15))
        };
        var data = VnPayProtocol.Canonical(values);
        db.PaymentTransactions.Add(payment);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new(payment.Reference, VnPayProtocol.Gateway + "?" + data + "&vnp_SecureHash=" + VnPayProtocol.Sign(Secret, data), null);
    }

    public async Task<string> ReceiveIpnAsync(Dictionary<string,string>? values, CancellationToken ct)
    {
        if (!ValidSignature(values)) return "97";
        var v = values!;
        return await ApplyAsync(v.GetValueOrDefault("vnp_TxnRef"), v.GetValueOrDefault("vnp_Amount"),
            v.GetValueOrDefault("vnp_ResponseCode"), v.GetValueOrDefault("vnp_TransactionStatus"),
            v.GetValueOrDefault("vnp_TransactionNo"), v.GetValueOrDefault("vnp_BankCode"),
            v.GetValueOrDefault("vnp_PayDate"), false, ct);
    }

    // QueryDR uses a different canonical format; never trust an unsigned response.
    public async Task<string> ReconcileAsync(int paymentId, string ip, CancellationToken ct)
    {
        if (!Enabled) return "Sandbox chưa bật.";
        var p = await db.PaymentTransactions.AsNoTracking().Include(x => x.Order).SingleOrDefaultAsync(x => x.Id == paymentId, ct);
        if (p is null || p.MerchantCode != Merchant || p.Order.PaymentEnvironment != PaymentEnvironment.Sandbox) return "Không tìm thấy giao dịch Sandbox.";
        var request = new Dictionary<string,string>
        {
            ["vnp_RequestId"]=Guid.NewGuid().ToString("N"), ["vnp_Version"]="2.1.0", ["vnp_Command"]="querydr",
            ["vnp_TmnCode"]=Merchant, ["vnp_TxnRef"]=p.Reference, ["vnp_TransactionDate"]=p.GatewayCreatedDate,
            ["vnp_CreateDate"]=VnPayProtocol.VietnamTime(DateTime.UtcNow), ["vnp_IpAddr"]=ip,
            ["vnp_OrderInfo"]="Gifter AI " + p.Order.Code
        };
        request["vnp_SecureHash"] = VnPayProtocol.Sign(Secret, string.Join("|", new[] {
            "vnp_RequestId","vnp_Version","vnp_Command","vnp_TmnCode","vnp_TxnRef","vnp_TransactionDate",
            "vnp_CreateDate","vnp_IpAddr","vnp_OrderInfo" }.Select(k => request[k])));
        try
        {
            using var result = await clients.CreateClient("VnPaySandbox").PostAsJsonAsync(VnPayProtocol.QueryGateway, request, ct);
            if (!result.IsSuccessStatusCode) return "VNPAY không phản hồi thành công; giữ nguyên trạng thái.";
            using var doc = JsonDocument.Parse(await result.Content.ReadAsStringAsync(ct));
            var root = doc.RootElement;
            string Get(string k) => root.TryGetProperty(k, out var x) && x.ValueKind is JsonValueKind.String or JsonValueKind.Number ? x.ToString() : "";
            var keys = new[] {"vnp_ResponseId","vnp_Command","vnp_ResponseCode","vnp_Message","vnp_TmnCode","vnp_TxnRef","vnp_Amount",
                "vnp_BankCode","vnp_PayDate","vnp_TransactionNo","vnp_TransactionType","vnp_TransactionStatus","vnp_OrderInfo","vnp_PromotionCode","vnp_PromotionAmount"};
            if (!VnPayProtocol.Verify(Secret, string.Join("|", keys.Select(Get)), Get("vnp_SecureHash")) ||
                Get("vnp_Command") != "querydr" || Get("vnp_TmnCode") != Merchant || Get("vnp_TxnRef") != p.Reference)
                return "Không xác minh được phản hồi QueryDR; giữ nguyên trạng thái.";
            if (Get("vnp_ResponseCode") != "00" || Get("vnp_TransactionType") != "01")
                return "VNPAY chưa xác nhận giao dịch thanh toán gốc. Kiểm tra Merchant Sandbox; không tự cấp lượt.";
            var code = await ApplyAsync(p.Reference, Get("vnp_Amount"), null, Get("vnp_TransactionStatus"),
                Get("vnp_TransactionNo"), Get("vnp_BankCode"), Get("vnp_PayDate"), true, ct);
            return "Kết quả đối soát: " + code + ". Xem trạng thái giao dịch bên dưới.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning("VNPAY QueryDR failed: {Type}", ex.GetType().Name);
            return "Không đối soát được; giữ nguyên trạng thái.";
        }
    }

    private async Task<string> ApplyAsync(string? reference, string? amount, string? response, string? status,
        string? gatewayId, string? bank, string? payDate, bool queryDr, CancellationToken ct)
    {
        if (!Guid.TryParseExact(reference, "N", out _)) return "01";
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var p = await db.PaymentTransactions.Include(x => x.Order).ThenInclude(o => o.Items)
                .SingleOrDefaultAsync(x => x.Reference == reference, ct);
            if (p is null || p.MerchantCode != Merchant || p.Order.PaymentEnvironment != PaymentEnvironment.Sandbox) return "01";
            if (!long.TryParse(amount, NumberStyles.None, CultureInfo.InvariantCulture, out var units) ||
                units != p.Amount * 100 || p.Amount != p.Order.Total) return "04";
            var successful = status == "00" && (queryDr || response == "00");
            if (p.Status is TransactionStatus.Succeeded or TransactionStatus.DuplicatePaid) return "02";
            if (!successful && p.Status is TransactionStatus.Failed or TransactionStatus.Cancelled) return "02";
            p.UpdatedAt = DateTime.UtcNow;
            if (!queryDr) p.ResponseCode = response;
            p.GatewayStatus = status;
            p.BankCode = bank;
            if (successful)
            {
                if (!long.TryParse(gatewayId, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number <= 0 ||
                    !DateTime.TryParseExact(payDate, "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var vietnamPaid))
                {
                    p.Status = TransactionStatus.Review; p.Note = "Thiếu mã hoặc ngày thanh toán hợp lệ.";
                }
                else if (await db.PaymentTransactions.AnyAsync(x => x.Id != p.Id && x.GatewayTransactionId == gatewayId, ct))
                {
                    p.Status = TransactionStatus.Review; p.Note = "Mã giao dịch gateway trùng giao dịch khác.";
                }
                else
                {
                    p.GatewayTransactionId = gatewayId;
                    p.PaidAt = DateTime.SpecifyKind(vietnamPaid.AddHours(-7), DateTimeKind.Utc);
                    var now = DateTime.UtcNow;
                    var changed = await db.Orders.Where(o => o.Id == p.OrderId && o.Status == OrderStatus.Pending &&
                        o.PaymentStatus == PaymentStatus.Unpaid).ExecuteUpdateAsync(s => s
                        .SetProperty(o => o.Status, OrderStatus.Completed).SetProperty(o => o.PaymentStatus, PaymentStatus.Paid)
                        .SetProperty(o => o.PaidAt, p.PaidAt), ct);
                    if (changed == 1)
                    {
                        foreach (var item in p.Order.Items)
                        {
                            var credits = checked(item.CreditsPerPackage * item.Quantity);
                            db.UserAiEntitlements.Add(new UserAiEntitlement
                            {
                                UserId=p.Order.UserId, OrderItemId=item.Id, TotalCredits=credits, RemainingCredits=credits,
                                ActivatedAt=now, ExpiresAt=item.DurationDays is int days ? now.AddDays(days) : null
                            });
                        }
                        p.Status = TransactionStatus.Succeeded; p.Note = null;
                    }
                    else { p.Status = TransactionStatus.DuplicatePaid; p.Note = "Đơn đã hoàn tất hoặc bị hủy. Cần đối soát, không cấp lượt lần nữa."; }
                }
            }
            else if (status == "02" && (queryDr || response is "09" or "10" or "11" or "12" or "13" or "24" or "51" or "65" or "75" or "79"))
            {
                p.Status = response == "24" ? TransactionStatus.Cancelled : TransactionStatus.Failed;
                p.Note = "Giao dịch không thành công; có thể thử lại.";
            }
            else
            {
                p.Status = TransactionStatus.Review; p.Note = "Chưa xác định kết quả hoặc cần đối soát. Không cấp lượt.";
            }
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return "00";
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning("VNPAY settlement failed: {Type}", ex.GetType().Name);
            return "99";
        }
    }
}
