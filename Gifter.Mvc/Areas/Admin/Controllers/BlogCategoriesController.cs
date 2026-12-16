using Gifter.Mvc.Data;
using Gifter.Mvc.Models;
using Gifter.Mvc.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Areas.Admin.Controllers;

[Area("Admin")]
public class BlogCategoriesController : Controller
{
    private readonly SqliteGifterContext _db;
    public BlogCategoriesController(SqliteGifterContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index() => View(await _db.BlogCategories
        .AsNoTracking().OrderBy(x => x.Name).ToListAsync());

    [HttpGet]
    public IActionResult Create() => View(new BlogCategoryFormViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BlogCategoryFormViewModel vm)
    {
        await ValidateRulesAsync(vm, null);
        if (!ModelState.IsValid) return View(vm);
        _db.BlogCategories.Add(new BlogCategory { Name = vm.Name.Trim() });
        if (!await TrySaveAsync(vm)) return View(vm);
        TempData["Success"] = "Đã tạo chủ đề.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var item = await _db.BlogCategories.FindAsync(id);
        if (item is null) return NotFound();
        return View(new BlogCategoryFormViewModel { Id = item.Id, Name = item.Name });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, BlogCategoryFormViewModel vm)
    {
        if (id != vm.Id) return BadRequest();
        var item = await _db.BlogCategories.FindAsync(id);
        if (item is null) return NotFound();
        await ValidateRulesAsync(vm, id);
        if (!ModelState.IsValid) return View(vm);
        item.Name = vm.Name.Trim();
        if (!await TrySaveAsync(vm)) return View(vm);
        TempData["Success"] = "Đã cập nhật chủ đề.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _db.BlogCategories.FindAsync(id);
        return item is null ? NotFound() : View(item);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var item = await _db.BlogCategories.FindAsync(id);
        if (item is null) return NotFound();
        if (await _db.BlogPosts.AnyAsync(x => x.CategoryId == id))
        {
            TempData["Error"] = "Hãy chuyển hoặc xóa các bài viết thuộc chủ đề trước.";
            return RedirectToAction(nameof(Index));
        }
        _db.BlogCategories.Remove(item);
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            TempData["Error"] = "Không thể xóa chủ đề đang được sử dụng.";
            return RedirectToAction(nameof(Index));
        }
        TempData["Success"] = "Đã xóa chủ đề.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateRulesAsync(BlogCategoryFormViewModel vm, int? currentId)
    {
        if (string.IsNullOrWhiteSpace(vm.Name)) return;
        var name = vm.Name.Trim();
        if (name.Length < 2) ModelState.AddModelError(nameof(vm.Name), "Tên chủ đề quá ngắn.");
        if (await _db.BlogCategories.AnyAsync(x => x.Name == name && (currentId == null || x.Id != currentId)))
            ModelState.AddModelError(nameof(vm.Name), "Chủ đề đã tồn tại.");
    }

    private async Task<bool> TrySaveAsync(BlogCategoryFormViewModel vm)
    {
        try { await _db.SaveChangesAsync(); return true; }
        catch (DbUpdateException)
        {
            ModelState.AddModelError(nameof(vm.Name), "Không lưu được chủ đề. Hãy kiểm tra tên trùng hoặc thử lại.");
            return false;
        }
    }
}
