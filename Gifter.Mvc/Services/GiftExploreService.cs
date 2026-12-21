using Gifter.Mvc.Models;
using Gifter.Mvc.Services.ProductSearch;
using Gifter.Mvc.ViewModels;

namespace Gifter.Mvc.Services;

public interface IGiftExploreService
{
    Task<GiftExploreViewModel> SearchAsync(GiftIdeaQuery query, CancellationToken ct);
}

public sealed class GiftExploreService(ProductSearchService productSearch) : IGiftExploreService
{
    public const int PageSize = 12;

    public async Task<GiftExploreViewModel> SearchAsync(GiftIdeaQuery query, CancellationToken ct)
    {
        var keyword = query.Keyword?.Trim() ?? "";
        var terms = new[]
        {
            GiftExploreOptions.TermFor(GiftExploreOptions.Categories, query.Category),
            GiftExploreOptions.TermFor(GiftExploreOptions.Recipients, query.Recipient),
            GiftExploreOptions.TermFor(GiftExploreOptions.Occasions, query.Occasion)
        }.OfType<string>().ToArray();

        // Chưa nhập gì thì không gọi API, tránh tốn lượt tìm kiếm khi người dùng vừa mở trang.
        if (keyword.Length == 0 && terms.Length == 0)
            return new GiftExploreViewModel { Query = query };

        // Danh mục, người nhận và dịp tặng không có trong dữ liệu của sàn nên được ghép vào từ khóa tìm kiếm.
        var searchText = string.Join(' ', new[] { keyword.Length > 0 ? keyword : "quà tặng" }.Concat(terms));
        var found = await productSearch.SearchAllAsync(searchText, keyword, ct);

        // Giá, sàn, sắp xếp và phân trang xử lý trên tập kết quả đã nhận.
        var budget = new Budget(query.MinPrice ?? 0, query.MaxPrice);
        var withinBudget = found.Offers.Where(offer => budget.Includes(offer.Price)).ToArray();
        var platforms = productSearch.EnabledPlatforms
            .Select(platform => new PlatformCount(platform, withinBudget.Count(offer => offer.Platform == platform)))
            .ToArray();

        var filtered = platforms.Any(platform => platform.Platform == query.Platform)
            ? withinBudget.Where(offer => offer.Platform == query.Platform)
            : withinBudget;

        return new GiftExploreViewModel
        {
            Query = query,
            HasSearched = true,
            Platforms = platforms,
            EmptyPlatforms = found.EmptyPlatforms,
            Results = PagedResult<ProductOffer>.Create(Sort(filtered, query.SortBy).ToArray(), query.Page, PageSize)
        };
    }

    // Sản phẩm thiếu số lượt bán hoặc đánh giá được xếp cuối.
    private static IEnumerable<ProductOffer> Sort(IEnumerable<ProductOffer> offers, string? sortBy) => sortBy switch
    {
        "price-asc" => offers.OrderBy(offer => offer.Price),
        "price-desc" => offers.OrderByDescending(offer => offer.Price),
        "popular" => offers.OrderByDescending(offer => offer.SoldCount ?? -1),
        "rating" => offers.OrderByDescending(offer => offer.Rating ?? -1).ThenByDescending(offer => offer.SoldCount ?? -1),
        _ => offers
    };
}
