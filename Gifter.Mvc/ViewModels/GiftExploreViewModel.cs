using Gifter.Mvc.Models;

namespace Gifter.Mvc.ViewModels;

public sealed class GiftExploreViewModel
{
    public GiftIdeaQuery Query { get; init; } = new();
    public PagedResult<ProductOffer> Results { get; init; } = new();

    // Số sản phẩm của từng sàn sau khi lọc giá, trước khi lọc theo sàn.
    public IReadOnlyList<PlatformCount> Platforms { get; init; } = [];

    public IReadOnlyList<string> EmptyPlatforms { get; init; } = [];
    public bool HasSearched { get; init; }
    public int TotalMatches => Platforms.Sum(platform => platform.Count);
}

public sealed record PlatformCount(string Platform, int Count);
