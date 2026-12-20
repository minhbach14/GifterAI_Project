using Gifter.Mvc.Data;
using Gifter.Mvc.Models;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Services;

public enum ReserveStatus { Reserved, NoCredits, InProgress, AlreadySucceeded }
public sealed record ReserveResult(ReserveStatus Status, int? LogId = null, string? ResultJson = null);

public sealed class AiUsageService(GifterContext db)
{
    public Task<long> BalanceAsync(int userId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        return db.UserAiEntitlements.Where(e => e.UserId == userId && e.ActivatedAt <= now && (e.ExpiresAt == null || e.ExpiresAt > now))
            .SumAsync(e => (long)e.RemainingCredits, ct);
    }

    public async Task<ReserveResult> ReserveAsync(int userId, string requestKey, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var old = await db.AiUsageLogs.AsNoTracking()
            .FirstOrDefaultAsync(l => l.UserId == userId && l.RequestKey == requestKey, ct);
        if (old?.Status == AiUsageStatus.Reserved) return new(ReserveStatus.InProgress);
        if (old?.Status == AiUsageStatus.Succeeded)
            return new(ReserveStatus.AlreadySucceeded, old.Id, old.ResultJson);

        var now = DateTime.UtcNow;
        var rightId = await db.UserAiEntitlements.AsNoTracking()
            .Where(e => e.UserId == userId && e.ActivatedAt <= now && e.RemainingCredits > 0 &&
                (e.ExpiresAt == null || e.ExpiresAt > now))
            .OrderBy(e => e.ExpiresAt == null).ThenBy(e => e.ExpiresAt).ThenBy(e => e.Id)
            .Select(e => (int?)e.Id).FirstOrDefaultAsync(ct);
        if (rightId is null) return new(ReserveStatus.NoCredits);
        // Trừ có điều kiện tại DB; không đọc rồi ghi lại số dư từ bộ nhớ.
        var changed = await db.UserAiEntitlements.Where(e => e.Id == rightId &&
                e.UserId == userId && e.ActivatedAt <= now && e.RemainingCredits > 0 && (e.ExpiresAt == null || e.ExpiresAt > now))
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.RemainingCredits, e => e.RemainingCredits - 1), ct);
        if (changed != 1) return new(ReserveStatus.NoCredits);

        int logId;
        if (old is null)
        {
            var log = new AiUsageLog { UserId = userId, UserAiEntitlementId = rightId.Value,
                RequestKey = requestKey, Status = AiUsageStatus.Reserved, CreatedAt = now, UpdatedAt = now };
            db.AiUsageLogs.Add(log);
            await db.SaveChangesAsync(ct);
            logId = log.Id;
            db.Entry(log).State = EntityState.Detached;
        }
        else
        {
            var updated = await db.AiUsageLogs.Where(l => l.Id == old.Id && l.Status == AiUsageStatus.Failed)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.Status, AiUsageStatus.Reserved)
                    .SetProperty(l => l.UserAiEntitlementId, rightId.Value)
                    .SetProperty(l => l.AttemptCount, l => l.AttemptCount + 1)
                    .SetProperty(l => l.UpdatedAt, now)
                    .SetProperty(l => l.ResultJson, (string?)null), ct);
            if (updated != 1) return new(ReserveStatus.InProgress);
            logId = old.Id;
        }
        await tx.CommitAsync(ct);
        return new(ReserveStatus.Reserved, logId);
    }

    // Gọi trong transaction lưu kết quả. Nếu không tìm thấy reservation, rollback.
    public async Task CompleteAsync(int logId, string? resultJson, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var rows = await db.AiUsageLogs.Where(l => l.Id == logId && l.Status == AiUsageStatus.Reserved)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.Status, AiUsageStatus.Succeeded)
                .SetProperty(l => l.ResultJson, resultJson).SetProperty(l => l.UpdatedAt, now), ct);
        if (rows != 1) throw new InvalidOperationException("Không còn lượt đã giữ hợp lệ.");
    }

    public async Task ReleaseAsync(int logId, CancellationToken ct)
    {
        // Lệnh hoàn lượt chỉ tác động khi trạng thái vẫn Reserved.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var rightId = await db.AiUsageLogs.AsNoTracking()
            .Where(l => l.Id == logId && l.Status == AiUsageStatus.Reserved)
            .Select(l => (int?)l.UserAiEntitlementId).FirstOrDefaultAsync(ct);
        if (rightId is null) return;
        var now = DateTime.UtcNow;
        var rows = await db.AiUsageLogs.Where(l => l.Id == logId && l.Status == AiUsageStatus.Reserved)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.Status, AiUsageStatus.Failed)
                .SetProperty(l => l.UpdatedAt, now), ct);
        if (rows == 1)
        {
            var restored = await db.UserAiEntitlements.Where(e => e.Id == rightId &&
                    e.RemainingCredits < e.TotalCredits)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.RemainingCredits, e => e.RemainingCredits + 1), ct);
            if (restored != 1) throw new InvalidOperationException("Không thể hoàn lượt; cần đối soát.");
        }
        await tx.CommitAsync(ct);
    }
}
