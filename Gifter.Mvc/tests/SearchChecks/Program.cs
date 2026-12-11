using System.Net;
using System.Text.Json;
using Gifter.Mvc.Models;
using Gifter.Mvc.Services.ProductSearch;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
    ["ProductSearch:Tiki:Enabled"] = "true", ["ProductSearch:TikTok:Enabled"] = "true", ["ProductSearch:Lazada:Enabled"] = "true",
    ["SearchApi:ApiKey"] = "test-only", ["SearchApi:CacheMinutes"] = "0"
}).Build();
using var http = new HttpClient(new FakeHandler());
var api = new SearchApiClient(http, config, NullLogger<SearchApiClient>.Instance);
var tiki = new FakeProvider("Tiki", [new("Bình giữ nhiệt", 120000, "https://tiki.vn/binh-p1.html", null, "Tiki"),
    new("Bình giữ nhiệt", 1000, "https://tiki.vn/binh-p2.html", null, "Tiki")]);
var lazada = new LazadaSearch(api, config);
var tiktok = new TikTokSearch(api, config);
using var cache = new MemoryCache(new MemoryCacheOptions());
var search = new ProductSearchService([tiki, lazada, tiktok], config, cache, NullLogger<ProductSearchService>.Instance);
var offers = await search.FindAsync("bình giữ nhiệt", new Budget(100000, 300000), default);
Check(offers.Length == 3 && offers.Select(x => x.Platform).Distinct().Count() == 3, "Each marketplace represented once");
Check(offers.All(x => x.Price >= 100000 && x.Price <= 300000), "Budget maintained");
Check(offers[0].Platform == "Tiki", "Primary order retained");
config["ProductSearch:TikTok:Enabled"] = "false";
Check((await search.FindAsync("bình giữ nhiệt", new Budget(100000, 300000), default)).Length == 2, "Provider disabled");
config["ProductSearch:TikTok:Enabled"] = "true";
config["SearchApi:ApiKey"] = "";
Check((await search.FindAsync("bình giữ nhiệt", new Budget(100000, 300000), default)).Single().Platform == "Tiki", "Missing API key isolated");
var old = JsonSerializer.Deserialize<ProductCard>("""{"id":"gift-1","name":"Bình","category":"Quà","price":100000,"currency":"VND","keywords":[],"description":"Lý do","imageIndex":0,"merchant":"Tiki","purchaseUrl":"https://tiki.vn/binh-p1.html","linkType":"product"}""", JsonSerializerOptions.Web);
Check(old is { Offers: null }, "Legacy JSON compatibility");
Console.WriteLine("All SearchChecks passed.");

static void Check(bool value, string name) { if (!value) throw new Exception("FAIL: " + name); Console.WriteLine("PASS: " + name); }
sealed class FakeProvider(string platform, ProductOffer[] offers) : IProductSearchProvider
{
    public string Platform => platform;
    public Task<ProductOffer[]> FindAsync(string query, CancellationToken ct) => Task.FromResult(offers);
}
sealed class FakeHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var query = request.RequestUri!.Query;
        if (request.Headers.Authorization?.Scheme != "Bearer") throw new Exception("Missing bearer scheme");
        var json = query.Contains("engine=lazada_search") && query.Contains("lazada_domain=lazada.vn")
            ? """{"search_information":{"currency":"VND"},"organic_results":[{"product_id":"L1","title":"Bình giữ nhiệt Lazada","extracted_price":150000.0,"link":"https://www.lazada.vn/products/binh-i1.html"}]}"""
            : query.Contains("engine=tiktok_shop_search") && query.Contains("country=VN")
            ? """{"organic_results":[{"product_id":"TT1","title":"Bình giữ nhiệt TikTok","currency":"VND","extracted_price":180000,"link":"https://shop.tiktok.com/vn/pdp/123"}]}"""
            : throw new Exception("Incorrect engine or market");
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
    }
}
