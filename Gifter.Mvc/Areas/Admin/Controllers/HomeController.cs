using System;
using Gifter.Mvc.Data;
using Microsoft.AspNetCore.Mvc;
<<<<<<< Updated upstream
=======
using Gifter.Mvc.Models;
>>>>>>> Stashed changes
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Areas.Admin.Controllers;

[Area("Admin")]
public class HomeController : Controller
{
    private readonly SqliteGifterContext _db;
    public HomeController(SqliteGifterContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        ViewBag.PackageCount = await _db.AiPackages.CountAsync();
        ViewBag.ActivePackageCount = await _db.AiPackages.CountAsync(x => x.IsActive);
        ViewBag.PostCount = await _db.BlogPosts.CountAsync();
        ViewBag.PublishedCount = await _db.BlogPosts.CountAsync(x => x.IsPublished);
        ViewBag.CategoryCount = await _db.BlogCategories.CountAsync();

        return View();
    }
}
