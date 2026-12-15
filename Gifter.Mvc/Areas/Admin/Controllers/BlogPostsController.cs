using Gifter.Mvc.Data;
using Gifter.Mvc.Helpers;
using Gifter.Mvc.Models;
using Gifter.Mvc.Services;
using Gifter.Mvc.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Areas.Admin.Controllers;

[Area("Admin")]
public class BlogPostsController : Controller
{
    private readonly SqliteGifterContext _db;
    private readonly BlogImageService _images;
    public BlogPostsController(SqliteGifterContext db, BlogImageService images)
    { _db = db; _images = images; }

    [HttpGet]
    public async Task<IActionResult> Index() => View(await _db.BlogPosts.AsNoTracking()
        .Include(x => x.Category).OrderByDescending(x => x.Id).ToListAsync());

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadCategoriesAsync();
        return View(new BlogPostFormViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> Create(BlogPostFormViewModel vm)
    {
        var slug = await ValidateRulesAsync(vm, null);
        if (!ModelState.IsValid)
        {
            await LoadCategoriesAsync(vm.CategoryId);
            return View(vm);
        }
        string? image;
        try { image = await _images.SaveAsync(vm.ImageFile); }
        catch (InvalidDataException ex)
        {
            ModelState.AddModelError(nameof(vm.ImageFile), ex.Message);
            await LoadCategoriesAsync(vm.CategoryId);
            return View(vm);
        }
        var post = new BlogPost { CoverImageUrl = image };
        Apply(post, vm, slug);
        _db.BlogPosts.Add(post);
        if (!await TrySaveAsync())
        {
            await LoadCategoriesAsync(vm.CategoryId);
            return View(vm);
        }
        TempData["Success"] = "Đã tạo bài viết.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var post = await _db.BlogPosts.FindAsync(id);
        if (post is null) return NotFound();
        await LoadCategoriesAsync(post.CategoryId);
        return View(new BlogPostFormViewModel
        {
            Id = post.Id, Title = post.Title, Slug = post.Slug, Summary = post.Summary,
            Content = post.Content, CategoryId = post.CategoryId,
            IsPublished = post.IsPublished, CoverImageUrl = post.CoverImageUrl
        });
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> Edit(int id, BlogPostFormViewModel vm)
    {
        if (id != vm.Id) return BadRequest();
        var post = await _db.BlogPosts.FindAsync(id);
        if (post is null) return NotFound();
        vm.CoverImageUrl = post.CoverImageUrl;
        var slug = await ValidateRulesAsync(vm, id);
        if (!ModelState.IsValid)
        {
            await LoadCategoriesAsync(vm.CategoryId);
            return View(vm);
        }
        string? image;
        try { image = await _images.SaveAsync(vm.ImageFile); }
        catch (InvalidDataException ex)
        {
            ModelState.AddModelError(nameof(vm.ImageFile), ex.Message);
            await LoadCategoriesAsync(vm.CategoryId);
            return View(vm);
        }
        Apply(post, vm, slug);
        if (image is not null) post.CoverImageUrl = image;
        post.UpdatedAt = DateTime.UtcNow;
        if (!await TrySaveAsync())
        {
            await LoadCategoriesAsync(vm.CategoryId);
            return View(vm);
        }
        TempData["Success"] = "Đã cập nhật bài viết.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var post = await _db.BlogPosts.Include(x => x.Category).FirstOrDefaultAsync(x => x.Id == id);
        return post is null ? NotFound() : View(post);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var post = await _db.BlogPosts.FindAsync(id);
        if (post is null) return NotFound();
        _db.BlogPosts.Remove(post);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã xóa bài viết.";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadCategoriesAsync(int selectedId = 0)
    {
        var categories = await _db.BlogCategories.AsNoTracking().OrderBy(x => x.Name).ToListAsync();
        ViewBag.CategoryList = new SelectList(categories, "Id", "Name", selectedId);
    }

    private async Task<string> ValidateRulesAsync(BlogPostFormViewModel vm, int? currentId)
    {
        var slug = string.IsNullOrWhiteSpace(vm.Slug)
            ? BlogSlugHelper.Generate(vm.Title ?? "") : vm.Slug.Trim();
        if (string.IsNullOrWhiteSpace(slug) || slug.Length > 200)
            ModelState.AddModelError(nameof(vm.Slug), "Slug không hợp lệ. Hãy nhập đường dẫn khác.");
        else if (await _db.BlogPosts.AnyAsync(x => x.Slug == slug && (currentId == null || x.Id != currentId)))
            ModelState.AddModelError(nameof(vm.Slug), "Slug đã tồn tại.");
        if (!await _db.BlogCategories.AnyAsync(x => x.Id == vm.CategoryId))
            ModelState.AddModelError(nameof(vm.CategoryId), "Chủ đề không tồn tại.");
        if (vm.Title?.Trim().Length < 5)
            ModelState.AddModelError(nameof(vm.Title), "Tiêu đề quá ngắn.");
        if (vm.Content?.Trim().Length < 10)
            ModelState.AddModelError(nameof(vm.Content), "Nội dung quá ngắn.");
        return slug;
    }

    private static void Apply(BlogPost post, BlogPostFormViewModel vm, string slug)
    {
        post.Title = vm.Title.Trim();
        post.Slug = slug;
        post.Summary = vm.Summary?.Trim();
        post.Content = vm.Content.Trim();
        post.CategoryId = vm.CategoryId;
        post.IsPublished = vm.IsPublished;
        if (post.IsPublished && post.PublishedAt is null) post.PublishedAt = DateTime.UtcNow;
    }

    private async Task<bool> TrySaveAsync()
    {
        try { await _db.SaveChangesAsync(); return true; }
        catch (DbUpdateException)
        {
            ModelState.AddModelError("", "Không thể lưu bài viết. Kiểm tra slug, chủ đề hoặc thử lại.");
            return false;
        }
    }
}
