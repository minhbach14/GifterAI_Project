using Gifter.Mvc.Services;
using Gifter.Mvc.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace Gifter.Mvc.Controllers;

public sealed class ExploreController(IGiftExploreService explore) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] GiftIdeaQuery query, CancellationToken ct) =>
        View(ModelState.IsValid
            ? await explore.SearchAsync(query, ct)
            : new GiftExploreViewModel { Query = query });
}
