using Gifter.Mvc.ViewModels;

namespace Gifter.Mvc.Models;

public sealed record ProductCard(
    string Id, string Name, string Category, int? Price, string Currency, string[] Keywords,
    string Description, int? ImageIndex, string Merchant, string PurchaseUrl, string LinkType, string? Reason,
    string? ImageUrl = null, string? IdeaName = null, string? SearchQuery = null, ProductOfferViewModel[]? Offers = null);
