namespace Gifter.Mvc.Models;

public sealed class CatalogProduct
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public int Price { get; set; }
    public string Currency { get; set; } = "";
    public string Description { get; set; } = "";
    public string[] Keywords { get; set; } = [];
    public string[] Interests { get; set; } = [];
    public string[] Purposes { get; set; } = [];
    public string[] Occasions { get; set; } = [];
    public string[] Recipients { get; set; } = [];
    public string[] MatchTerms { get; set; } = [];
    public int? ImageIndex { get; set; }
    public string Merchant { get; set; } = "";
    public string PurchaseUrl { get; set; } = "";
    public string LinkType { get; set; } = "";
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
}
