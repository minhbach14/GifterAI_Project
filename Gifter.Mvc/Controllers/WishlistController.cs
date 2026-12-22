using Gifter.Mvc.Helpers;
using Gifter.Mvc.Models;
using Gifter.Mvc.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gifter.Mvc.Controllers;

[Authorize(Roles = Roles.Customer)]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WishlistController(WishlistService wishlist) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Challenge();
        await HttpContext.Session.LoadAsync(ct);
        return View(wishlist.Get(id));
    }

    [HttpGet]
    public async Task<IActionResult> State(CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Unauthorized();
        await HttpContext.Session.LoadAsync(ct);
        return Snapshot(id, "");
    }

    [HttpPost]
    [RequestSizeLimit(16384)]
    public async Task<IActionResult> Set([FromBody] WishlistChange? change, CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Unauthorized();
        if (!ModelState.IsValid || change is null ||
            WishlistService.Validate(change) is not { } item)
            return BadRequest(new { success = false, message = "Thông tin sản phẩm không hợp lệ." });

        await HttpContext.Session.LoadAsync(ct);
        if (!wishlist.Set(id, item, change.Saved == true))
            return BadRequest(new { success = false, message = $"Danh sách chỉ lưu tối đa {WishlistService.MaxItems} sản phẩm." });

        var result = Snapshot(id, change.Saved == true
            ? "Đã lưu vào danh sách yêu thích." : "Đã bỏ lưu sản phẩm.");
        await HttpContext.Session.CommitAsync(ct);
        return result;
    }

    [HttpPost]
    public async Task<IActionResult> Clear(CancellationToken ct)
    {
        if (CurrentUser.GetId(User) is not int id) return Unauthorized();
        await HttpContext.Session.LoadAsync(ct);
        wishlist.Clear(id);
        var result = Snapshot(id, "Đã xóa toàn bộ danh sách yêu thích.");
        await HttpContext.Session.CommitAsync(ct);
        return result;
    }

    private JsonResult Snapshot(int id, string message)
    {
        var items = wishlist.Get(id);
        return Json(new { success = true, message, count = items.Count,
            items = items.Select(x => new { x.Platform, x.Url }).ToArray() });
    }
}
