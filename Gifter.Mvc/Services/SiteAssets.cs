namespace Gifter.Mvc.Services;

public sealed class SiteAssets(IWebHostEnvironment environment)
{
    public bool HasLogo => Has("logo.svg");
    public bool HasIcon => Has("icon.svg");
    public bool HasHero => Has("hero-banner.svg");

    private bool Has(string file) => environment.WebRootFileProvider.GetFileInfo("assets/images/" + file).Exists;
}
