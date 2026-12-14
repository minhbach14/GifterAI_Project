using Gifter.Mvc.Data;
using Gifter.Mvc.Models;
using Gifter.Mvc.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Areas.Admin.Controllers;

[Area("Admin")]
public class AiPackagesController : Controller
{
    private readonly SqliteGifterContext _db;
    public AiPackagesController(SqliteGifterContext db) => _db = db;

    // READ: danh sách toàn bộ gói, kể cả gói ngừng kinh doanh.
    [HttpGet]
    public async Task<IActionResult> Index() => View(await _db.AiPackages
        .AsNoTracking().OrderByDescending(x => x.Id).ToListAsync());

    // CREATE: tạo gói
    [HttpGet]
    public IActionResult Create() => View(new AiPackageFormViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AiPackageFormViewModel vm)
    {
        await ValidateRulesAsync(vm, null);
        if (!ModelState.IsValid) return View(vm);
        var entity = new AiPackage();
        Apply(entity, vm);
        _db.AiPackages.Add(entity);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã tạo gói AI.";
        return RedirectToAction(nameof(Index));
    }

    // EDIT: chỉnh sửa thông tin gói 
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var entity = await _db.AiPackages.FindAsync(id);
        if (entity is null) return NotFound();
        return View(new AiPackageFormViewModel
        {
            Id = entity.Id, Name = entity.Name, Description = entity.Description,
            Price = entity.Price, Credits = entity.Credits, IsActive = entity.IsActive
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AiPackageFormViewModel vm)
    {
        if (id != vm.Id) return BadRequest();
        var entity = await _db.AiPackages.FindAsync(id);
        if (entity is null) return NotFound();
        await ValidateRulesAsync(vm, id);
        if (!ModelState.IsValid) return View(vm);
        Apply(entity, vm);
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã cập nhật gói AI.";
        return RedirectToAction(nameof(Index));
    }

    // DELETE: xóa dữ liệu gói
    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var entity = await _db.AiPackages.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return entity is null ? NotFound() : View(entity);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var entity = await _db.AiPackages.FindAsync(id);
        if (entity is null) return NotFound();
        if (entity.IsActive)
        {
            TempData["Error"] = "Hãy ngừng kinh doanh gói trước khi xóa.";
            return RedirectToAction(nameof(Index));
        }
        // Bài 8: bổ sung kiểm tra OrderItem phục vụ nghiệp vụ mua gói
        // Không xóa gói từng được mua.
        _db.AiPackages.Remove(entity);
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            TempData["Error"] = "Không thể xóa gói đang được dữ liệu khác sử dụng.";
            return RedirectToAction(nameof(Index));
        }
        TempData["Success"] = "Đã xóa gói AI.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateRulesAsync(AiPackageFormViewModel vm, int? currentId)
    {
        if (string.IsNullOrWhiteSpace(vm.Name)) return;
        if (vm.Name.Trim().Length < 3)
            ModelState.AddModelError(nameof(vm.Name), "Tên gói cần ít nhất 3 ký tự sau khi bỏ khoảng trắng.");
        var name = vm.Name.Trim();
        if (await _db.AiPackages.AnyAsync(x => x.Name == name && (currentId == null || x.Id != currentId)))
            ModelState.AddModelError(nameof(vm.Name), "Tên gói đã tồn tại.");
    }

    private static void Apply(AiPackage entity, AiPackageFormViewModel vm)
    {
        entity.Name = vm.Name.Trim();
        entity.Description = vm.Description?.Trim();
        entity.Price = vm.Price!.Value;
        entity.Credits = vm.Credits!.Value;
        entity.IsActive = vm.IsActive;
    }
}
