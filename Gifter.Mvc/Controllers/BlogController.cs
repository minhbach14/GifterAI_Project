using Gifter.Mvc.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Controllers;

public class BlogController : Controller
{
    private readonly SqliteGifterContext _db;
    public BlogController(SqliteGifterContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index() => View(await _db.BlogPosts.AsNoTracking()
        .Include(x => x.Category).Where(x => x.IsPublished)
        .OrderByDescending(x => x.PublishedAt).ThenByDescending(x => x.Id).ToListAsync());

    // /Blog/Details/qua-sinh-nhat
    [HttpGet]
    public async Task<IActionResult> Details(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();
        var post = await _db.BlogPosts.AsNoTracking().Include(x => x.Category)
            .FirstOrDefaultAsync(x => x.IsPublished && x.Slug == id);
        return post is null ? NotFound() : View(post);
    }
}
