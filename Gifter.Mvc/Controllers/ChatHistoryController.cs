using Gifter.Mvc.Helpers;
using Gifter.Mvc.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gifter.Mvc.Controllers;

[Authorize]
[ApiController]
[Route("api/chat-history")]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ChatHistoryController(ChatHistoryService history, AiUsageService usage, IConfiguration config) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
        => CurrentUser.GetId(User) is int id ? Ok(await history.ListAsync(id, ct)) : Unauthorized();

    [HttpGet("balance")]
    public async Task<IActionResult> Balance(CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Unauthorized();
        return Ok(new { credits = await usage.BalanceAsync(id, ct),
            enforced = config.GetValue<bool>("AiUsage:EnforceQuota") });
    }

    [HttpGet("{conversationId}")]
    public async Task<IActionResult> Read(string conversationId, CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Unauthorized();
        var turns = await history.ReadAsync(id, conversationId, ct);
        return turns is null ? NotFound() : Ok(turns);
    }

    public sealed record RenameRequest(string? Title);
    [HttpPost("{conversationId}/rename")]
    public async Task<IActionResult> Rename(string conversationId, RenameRequest request, CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Unauthorized();
        var title = request.Title?.Trim();
        if (title is null || title.Length is < 1 or > 100)
            return BadRequest(new { message = "Tên hội thoại dài 1–100 ký tự." });
        return await history.RenameAsync(id, conversationId, title, ct) ? NoContent() : NotFound();
    }

    [HttpDelete("{conversationId}")]
    public async Task<IActionResult> Delete(string conversationId, CancellationToken ct)
        => CurrentUser.GetId(User) is not int id ? Unauthorized() :
            await history.DeleteAsync(id, conversationId, ct) ? NoContent() : NotFound();
}
