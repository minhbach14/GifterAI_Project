using System.Text.RegularExpressions;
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
public sealed partial class GiftsController(BrowserIdentity browser, GiftStore store, GiftAdvisor advisor) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting("gift-search")]
    public async Task<IActionResult> Find(FindRequest request, CancellationToken ct)
    {
        if (browser.Read(HttpContext) is not { } owner)
            return BadRequest(new { message = "Phiên làm việc đã hết. Bạn tải lại trang rồi thử lại nhé." });
        if (!ValidId(request.ConversationId) || !ValidId(request.RequestId) || !ValidInput(request.UserInput))
            return BadRequest(new { message = "Yêu cầu chưa hợp lệ. Bạn kiểm tra mô tả hoặc lựa chọn rồi gửi lại nhé." });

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

        try
        {
            var reply = await advisor.RecommendAsync(request.ConversationId!, request.UserInput!, previous, ct);
            var saved = await store.SaveAsync(owner, request.RequestId!, reply, ct);
            return Ok(saved.Result);
        }
        catch (GiftGenerationException error)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = error.Message });
        }
    }

    [HttpPost("refine")]
    [EnableRateLimiting("gift-search")]
    public async Task<IActionResult> Refine(RefineRequest request, CancellationToken ct)
    {
        if (browser.Read(HttpContext) is not { } owner)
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

        try
        {
            return Ok(new { products = await advisor.RefineAsync(reply, filters, ct) });
        }
        catch (GiftGenerationException error)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = error.Message });
        }
    }

    [HttpPost("feedback")]
    public async Task<IActionResult> Feedback(FeedbackRequest request, CancellationToken ct)
    {
        if (browser.Read(HttpContext) is not { } owner)
            return BadRequest(new { message = "Phiên làm việc đã hết. Bạn tải lại trang rồi thử lại nhé." });
        if (!ValidId(request.ConversationId) || !ValidId(request.MessageId)
            || request.Rating is not (null or "useful" or "unhelpful"))
            return BadRequest(new { message = "Đánh giá chưa hợp lệ." });

        var saved = await store.RateAsync(owner, request.ConversationId!, request.MessageId!, request.Rating, ct);
        return saved ? NoContent() : NotFound(new { message = "Gifter không tìm thấy câu trả lời để lưu đánh giá." });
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
