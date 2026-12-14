
using Gifter.Mvc.Models;

namespace Gifter.Mvc.ViewModels;

public sealed class GiftExploreViewModel
{
    public GiftIdeaQuery Query { get; init; } = new();

    public PagedResult<CatalogProduct> Results { get; init; } = new();

    public IReadOnlyList<Category> Categories { get; init; } = [];
}
