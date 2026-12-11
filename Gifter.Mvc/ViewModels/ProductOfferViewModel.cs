using Gifter.Mvc.Models;

namespace Gifter.Mvc.ViewModels;

public sealed record ProductOfferViewModel(string Platform, string Name, int Price, string Url)
{
    public static ProductOfferViewModel From(ProductOffer offer) => new(offer.Platform, offer.Name, offer.Price, offer.Url);
}
