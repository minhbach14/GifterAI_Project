using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Gifter.Mvc.Models;
using Microsoft.Extensions.Configuration;

namespace Gifter.Mvc.Services.ProductSearch;

public sealed class LazadaSearch : IProductSearchProvider
{
    private readonly SearchApiClient _searchApi;
    private readonly IConfiguration _configuration;

    public string Platform => "Lazada";

    public LazadaSearch(SearchApiClient searchApi, IConfiguration configuration)
    {
        _searchApi = searchApi;
        _configuration = configuration;
    }

    public async Task<ProductOffer[]> FindAsync(string query, CancellationToken ct)
    {
        if (!_configuration.GetValue<bool>("ProductSearch:Lazada:Enabled")
            || string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<ProductOffer>();
        }

        query = query.Trim();
        if (query.Length > 500)
            query = query[..500];

        // Gifter chỉ hiển thị giá bằng VND, nên cố định thị trường Việt Nam.
        var parameters = new Dictionary<string, string?>
        {
            ["lazada_domain"] = "lazada.vn",
            ["language"] = "vi",
            ["sort_by"] = _configuration["ProductSearch:Lazada:SortBy"] ?? "best_match"
        };

        var products = await _searchApi.SearchAsync(
            "lazada_search", query, parameters, ct);

        return products.Select(Read).OfType<ProductOffer>().ToArray();
    }

    private ProductOffer? Read(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
            return null;

        var name = SearchJson.Name(item, "title");
        var price = SearchJson.Vnd(item, "extracted_price");
        var url = SearchJson.Https(SearchJson.Text(item, "link"), "lazada.vn");

        if (name is null || price is null || price.Value <= 0 || url is null)
            return null;

        var currency = SearchJson.Text(item, "currency");
        if (!string.IsNullOrWhiteSpace(currency)
            && !string.Equals(currency, "VND", StringComparison.OrdinalIgnoreCase))
            return null;

        return new ProductOffer(
            name,
            price.Value,
            url,
            SearchJson.Https(SearchJson.Text(item, "thumbnail")),
            Platform,
            SearchJson.Rating(item, "rating"),
            SearchJson.Count(item, "extracted_items_sold"),
            SearchJson.Text(SearchJson.Get(item, "seller"), "name"),
            SearchJson.Text(item, "product_id"));
    }
}
