using Gifter.Mvc.Services;
using Gifter.Mvc.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace Gifter.Mvc.Controllers;

[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WishlistController(IWishlistService wishlist) : Controller
{
    [HttpGet]
    public IActionResult Index(string? sortBy)
    {
        var items = wishlist.GetItems();
        var sorted = sortBy switch
        {
            "price-asc" => items.OrderBy(item => item.Price ?? int.MaxValue),
            "price-desc" => items.OrderByDescending(item => item.Price ?? -1),
            _ => items.OrderByDescending(item => item.SavedAt)
        };
        return View(new WishlistViewModel(sorted.ToArray(), sortBy));
    }

    // Trả JSON để nút trái tim cập nhật mà không tải lại trang.
    [HttpPost]
    public IActionResult Toggle([FromForm] WishlistInput input) =>
        (ModelState.IsValid ? wishlist.Toggle(input) : WishlistToggleResult.InvalidProduct) switch
        {
            WishlistToggleResult.Added => Json(new { saved = true, count = wishlist.GetItems().Count }),
            WishlistToggleResult.Removed => Json(new { saved = false, count = wishlist.GetItems().Count }),
            WishlistToggleResult.Full => Conflict(new { message = "Danh sách yêu thích đã đầy. Bạn bỏ bớt vài món rồi lưu tiếp nhé." }),
            _ => BadRequest(new { message = "Chưa thể lưu món quà này." })
        };

    [HttpPost]
    public IActionResult Remove(string url, string? sortBy)
    {
        wishlist.Remove(url);
        return RedirectToAction(nameof(Index), new { sortBy });
    }
}
