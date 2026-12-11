using Gifter.Mvc.Services;
using Gifter.Mvc.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace Gifter.Mvc.ViewComponents;

public sealed class GiftGuideViewComponent : ViewComponent
{
    public IViewComponentResult Invoke()
    {
        var recipients = new GuideOptionViewModel[] { new GuideOptionViewModel("mom", "Mẹ"), new("dad", "Bố"), new("partner", "Người yêu"), new("friend", "Bạn bè") };
        var ages = GiftRules.Ages.Select(x => new GuideOptionViewModel(x.Key, x.Value)).ToArray();
        var occasions = GiftRules.Occasions.Select(x => new GuideOptionViewModel(x.Key, x.Value)).ToArray();
        var budgets = new GuideOptionViewModel[] { new GuideOptionViewModel("any", "Linh hoạt"), new("under300", "Dưới 300.000 đ"), new("300-500", "300.000-500.000 đ"), new("500-1000", "500.000-1.000.000 đ"), new("over1000", "Trên 1.000.000 đ") };
        return View(new GiftGuideViewModel(recipients, ages, occasions, budgets));
    }
}
