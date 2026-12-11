namespace Gifter.Mvc.ViewModels;

public sealed record HomeViewModel(bool HasIcon, bool HasHero, int RequestTimeoutMs);
public sealed record GuideOptionViewModel(string Value, string Label);
public sealed record GiftGuideViewModel(GuideOptionViewModel[] Recipients, GuideOptionViewModel[] Ages,
    GuideOptionViewModel[] Occasions, GuideOptionViewModel[] Budgets);
