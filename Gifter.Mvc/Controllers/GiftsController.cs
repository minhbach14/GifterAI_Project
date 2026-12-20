using System.Text.RegularExpressions;
using System.Text.Json;
using Gifter.Mvc.Data;
using Gifter.Mvc.Helpers;
using Microsoft.EntityFrameworkCore;
using Gifter.Mvc.Models;
using Gifter.Mvc.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Gifter.Mvc.Controllers;

[ApiController]
[Route("api/gifts")]
[AutoValidateAntiforgeryToken]
[RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed partial class GiftsController(BrowserIdentity browser, GiftStore store,
    GiftAdvisor advisor, GifterContext db, ChatHistoryService history, AiUsageService usage,
    IConfiguration config, ILogger<GiftsController> logger) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting("gift-search")]
    public async Task<IActionResult> Find(FindRequest request, CancellationToken ct)
    {
        if (Owner() is not { } owner)
            return BadRequest(new { message = "Phiên làm việc đã hết. Bạn tải lại trang rồi thử lại nhé." });
        if (!ValidId(request.ConversationId) || !ValidId(request.RequestId) || !ValidInput(request.UserInput))
            return BadRequest(new { message = "Yêu cầu chưa hợp lệ. Bạn kiểm tra mô tả hoặc lựa chọn rồi gửi lại nhé." });

        var userId = CurrentUser.GetId(User);
        if (userId is int uid && await history.IsDeletedAsync(uid, request.ConversationId!, ct))
            return NotFound(new { message = "Hội thoại đã được xóa." });

        var existing = await store.FindByRequestAsync(owner, request.ConversationId!, request.RequestId!, ct);
        if (existing is not null)
            return existing.Result.Meta.Mode == GiftAdvisor.Mode
                ? Ok(existing.Result)
                : Conflict(new { message = "Đây là lượt từ phiên bản cũ. Hãy chọn Bắt đầu lại để dùng Gemini." });

        SavedReply? previous = null;
        if (request.PreviousMessageId is { } previousId)
        {
            if (!ValidId(previousId))
                return BadRequest(new { message = "Mã hội thoại chưa hợp lệ." });

            previous = await store.FindByMessageAsync(owner, request.ConversationId!, previousId, ct);
            if (previous is null)
                return NotFound(new { message = "Phiên gợi ý trước không còn khả dụng. Bạn hãy bắt đầu lại." });
        }

        int? logId = null;
        if (EnforceQuota)
        {
            if (userId is null) return Unauthorized(new { message = "Đăng nhập để sử dụng lượt AI." });
            if (!User.IsInRole(Roles.Customer)) return StatusCode(403, new { message = "Dùng tài khoản khách hàng để thử gói AI." });
            var reservation = await usage.ReserveAsync(userId.Value,
                $"find:{request.ConversationId}:{request.RequestId}", ct);
            if (reservation.Status != ReserveStatus.Reserved)
            {
                if (reservation.Status == ReserveStatus.AlreadySucceeded &&
                    await store.FindByRequestAsync(owner, request.ConversationId!, request.RequestId!, ct) is { } replay)
                    return Ok(replay.Result);
                return ReserveError(reservation.Status);
            }
            logId = reservation.LogId;
        }
        var completed = false;
        try
        {
            // Gọi API bên ngoài transaction SQLite.
            var reply = await advisor.RecommendAsync(request.ConversationId!, request.UserInput!, previous, ct);
            await using var tx = await db.Database.BeginTransactionAsync(CancellationToken.None);
            if (userId is int id) await history.TouchAsync(id, request.ConversationId!, reply.Prompt, CancellationToken.None);
            var saved = await store.SaveAsync(owner, request.RequestId!, reply, CancellationToken.None, userId);
            if (logId is int l) await usage.CompleteAsync(l, null, CancellationToken.None);
            await tx.CommitAsync(CancellationToken.None);
            completed = true;
            return Ok(saved.Result);
        }
        catch (ConversationDeletedException)
        {
            return Conflict(new { message = "Hội thoại đã được xóa." });
        }
        catch (GiftGenerationException error)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = error.Message });
        }
        finally
        {
            if (!completed && logId is int l) await ReleaseSafelyAsync(l);
        }
    }

    [HttpPost("refine")]
    [EnableRateLimiting("gift-search")]
    public async Task<IActionResult> Refine(RefineRequest request, CancellationToken ct)
    {
        if (Owner() is not { } owner)
            return BadRequest(new { message = "Phiên làm việc đã hết. Bạn tải lại trang rồi thử lại nhé." });
        if (!ValidId(request.ConversationId) || !ValidId(request.MessageId))
            return BadRequest(new { message = "Mã gợi ý chưa hợp lệ." });

        var reply = await store.FindByMessageAsync(owner, request.ConversationId!, request.MessageId!, ct);
        if (reply is null)
            return NotFound(new { message = "Gợi ý này không còn khả dụng. Bạn hãy bắt đầu lại." });

        if (reply.Result.Meta.Mode != GiftAdvisor.Mode)
            return Conflict(new { message = "Hãy bắt đầu lượt tìm mới để tinh chỉnh với Gemini." });

        var filters = request.Filters ?? [];
        if (filters.Any(filter => !reply.Result.Questions.Any(question =>
            question.Id == filter.Key && question.Options.Any(option => option.Value == filter.Value))))
            return BadRequest(new { message = "Một lựa chọn tinh chỉnh chưa hợp lệ. Bạn hãy tải lại gợi ý." });

        // Reset bộ lọc không gọi Gemini, không tính lượt.
        if (filters.Values.All(value => value == "any"))
            return Ok(new { products = reply.Result.Products });

        int? logId = null;
        if (EnforceQuota)
        {
            if (CurrentUser.GetId(User) is not int userId)
                return Unauthorized(new { message = "Đăng nhập để sử dụng lượt AI." });
            if (!User.IsInRole(Roles.Customer)) return StatusCode(403, new { message = "Dùng tài khoản khách hàng để thử gói AI." });
            if (!ValidId(request.RequestId))
                return BadRequest(new { message = "Thiếu mã yêu cầu tinh chỉnh." });
            var reservation = await usage.ReserveAsync(userId,
                $"refine:{request.ConversationId}:{request.RequestId}", ct);
            if (reservation.Status == ReserveStatus.AlreadySucceeded && reservation.ResultJson is not null)
                return Ok(new { products = JsonSerializer.Deserialize<ProductCard[]>(reservation.ResultJson, JsonSerializerOptions.Web) });
            if (reservation.Status != ReserveStatus.Reserved) return ReserveError(reservation.Status);
            logId = reservation.LogId;
        }
        var completed = false;
        try
        {
            var products = await advisor.RefineAsync(reply, filters, ct);
            if (logId is int l)
            {
                await using var tx = await db.Database.BeginTransactionAsync(CancellationToken.None);
                await usage.CompleteAsync(l, JsonSerializer.Serialize(products, JsonSerializerOptions.Web), CancellationToken.None);
                await tx.CommitAsync(CancellationToken.None);
            }
            completed = true;
            return Ok(new { products });
        }
        catch (GiftGenerationException error)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = error.Message });
        }
        finally
        {
            if (!completed && logId is int l) await ReleaseSafelyAsync(l);
        }
    }

    [HttpPost("feedback")]
    public async Task<IActionResult> Feedback(FeedbackRequest request, CancellationToken ct)
    {
        if (Owner() is not { } owner)
            return BadRequest(new { message = "Phiên làm việc đã hết. Bạn tải lại trang rồi thử lại nhé." });
        if (!ValidId(request.ConversationId) || !ValidId(request.MessageId)
            || request.Rating is not (null or "useful" or "unhelpful"))
            return BadRequest(new { message = "Đánh giá chưa hợp lệ." });

        var saved = await store.RateAsync(owner, request.ConversationId!, request.MessageId!, request.Rating, ct);
        return saved ? NoContent() : NotFound(new { message = "Gifter không tìm thấy câu trả lời để lưu đánh giá." });
    }

    private bool EnforceQuota => config.GetValue<bool>("AiUsage:EnforceQuota");

    private string? Owner()
        => User.Identity?.IsAuthenticated == true
            ? CurrentUser.GetId(User) is int id ? CurrentUser.OwnerKey(id) : null
            : browser.Read(HttpContext);

    private IActionResult ReserveError(ReserveStatus status) => status switch
    {
        ReserveStatus.NoCredits => StatusCode(402, new { message = "Bạn đã hết lượt AI. Hãy chọn gói trên trang Pricing." }),
        ReserveStatus.InProgress => Conflict(new { message = "Yêu cầu đang được xử lý. Vui lòng thử lại sau." }),
        _ => Conflict(new { message = "Yêu cầu đã hoàn tất nhưng kết quả không còn khả dụng." })
    };

    private async Task ReleaseSafelyAsync(int logId)
    {
        try { await usage.ReleaseAsync(logId, CancellationToken.None); }
        catch (Exception ex) { logger.LogError(ex, "Không hoàn được lượt AI {LogId}; cần đối soát", logId); }
    }

    private static bool ValidInput(UserInput? input)
    {
        if (input?.Prompt?.Trim().Length is not (>= 8 and <= 1500) || input.Prompt.Length > 1500)
            return false;
        if (input.Mode == "describe")
            return input.Guide is null;

        return input.Mode == "guide" && input.Guide is { } guide
            && guide.Recipient is "mom" or "dad" or "partner" or "friend"
            && (string.IsNullOrEmpty(guide.Age) || GiftRules.Ages.ContainsKey(guide.Age))
            && guide.Occasion is not null && GiftRules.Occasions.ContainsKey(guide.Occasion)
            && guide.Budget is not null && GiftRules.Budgets.ContainsKey(guide.Budget)
            && guide.Details?.Length is null or <= 1000;
    }

    private static bool ValidId(string? value) => value is not null && IdPattern().IsMatch(value);

    [GeneratedRegex(@"\A[a-zA-Z0-9_-]{1,80}\z")]
    private static partial Regex IdPattern();
}
