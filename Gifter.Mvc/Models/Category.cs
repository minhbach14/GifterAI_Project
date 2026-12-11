namespace Gifter.Mvc.Models;

public sealed class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<CatalogProduct> Products { get; } = [];
}
