using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Gifter.Mvc.Models;
using Microsoft.Extensions.Configuration;

namespace Gifter.Mvc.Services.ProductSearch;

public sealed class TikTokSearch : IProductSearchProvider
{
    private readonly SearchApiClient _searchApi;
    private readonly IConfiguration _configuration;

    public string Platform => "TikTok Shop";

    public TikTokSearch(SearchApiClient searchApi, IConfiguration configuration)
    {
        _searchApi = searchApi;
        _configuration = configuration;
    }

    public async Task<ProductOffer[]> FindAsync(string query, CancellationToken ct)
    {
        if (!_configuration.GetValue<bool>("ProductSearch:TikTok:Enabled")
            || string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<ProductOffer>();
        }

        query = query.Trim();
        if (query.Length > 100)
            query = query[..100];

        // Gifter chỉ hiển thị giá bằng VND, nên cố định thị trường Việt Nam.
        var parameters = new Dictionary<string, string?>
        {
            ["country"] = "VN",
            ["sort_by"] = _configuration["ProductSearch:TikTok:SortBy"] ?? "relevance"
        };

        var products = await _searchApi.SearchAsync(
            "tiktok_shop_search", query, parameters, ct);

        return products.Select(Read).OfType<ProductOffer>().ToArray();
    }

    private ProductOffer? Read(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
            return null;

        var currency = SearchJson.Text(item, "currency");
        if (!string.IsNullOrWhiteSpace(currency)
            && !string.Equals(currency, "VND", StringComparison.OrdinalIgnoreCase))
            return null;

        var name = SearchJson.Name(item, "title");
        var price = SearchJson.Vnd(item, "extracted_price");
        var url = SearchJson.Https(SearchJson.Text(item, "link"),
            "tiktok.com", "shop.tiktok.com");

        if (name is null || price is null || price.Value <= 0 || url is null)
            return null;

        return new ProductOffer(
            name,
            price.Value,
            url,
            SearchJson.Https(SearchJson.Text(item, "thumbnail")),
            Platform,
            SearchJson.Rating(item, "rating"),
            SearchJson.Count(item, "items_sold"),
            SearchJson.Text(SearchJson.Get(item, "seller"), "name"),
            SearchJson.Text(item, "product_id"));
    }
}
