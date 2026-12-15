using Gifter.Mvc.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Controllers;

public class PricingController : Controller
{
    private readonly SqliteGifterContext _db;
    public PricingController(SqliteGifterContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index() =>
        View(await _db.AiPackages.AsNoTracking()
            .Where(x => x.IsActive).
            OrderBy(x => x.Price).
            ThenBy(x => x.Id).
            ToListAsync());
}
