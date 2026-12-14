
namespace Gifter.Mvc.ViewModels;

public sealed class GiftIdeaQuery
{
    public string? Keyword { get; set; }

    public int? CategoryId { get; set; }

    public string? Recipient { get; set; }

    public string? Occasion { get; set; }

    public int? MinPrice { get; set; }

    public int? MaxPrice { get; set; }

    public string SortBy { get; set; } = "name";

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 12;
}
