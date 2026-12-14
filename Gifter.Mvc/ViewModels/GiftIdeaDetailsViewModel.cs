
using Gifter.Mvc.Models;

namespace Gifter.Mvc.ViewModels;

public sealed class GiftIdeaDetailsViewModel
{
    public CatalogProduct Product { get; init; } = null!;

    public IReadOnlyList<ProductOffer> Offers { get; init; } = [];

    public string? SelectedPlatform { get; init; }
}
