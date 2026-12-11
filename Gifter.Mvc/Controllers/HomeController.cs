using Gifter.Mvc.Services;
using Gifter.Mvc.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace Gifter.Mvc.Controllers;

public sealed class HomeController(BrowserIdentity browser, SiteAssets assets, IConfiguration configuration) : Controller
{
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Index()
    {
        browser.Ensure(HttpContext);
        var timeout = (Math.Clamp(configuration.GetValue("Gemini:TimeoutSeconds", 18), 2, 50)
            + Math.Max(7, Math.Clamp(configuration.GetValue("SearchApi:TimeoutSeconds", 20), 2, 60)) + 15) * 1000;
        return View(new HomeViewModel(assets.HasIcon, assets.HasHero, timeout));
    }

    [HttpGet("/index.html")]
    public IActionResult LegacyIndex() => RedirectToAction(nameof(Index));
}
