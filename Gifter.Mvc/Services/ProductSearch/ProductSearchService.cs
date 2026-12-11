using System.Diagnostics;
using System.Text.RegularExpressions;
using Gifter.Mvc.Models;
using Microsoft.Extensions.Caching.Memory;

namespace Gifter.Mvc.Services.ProductSearch;

public sealed class ProductSearchService(
    IEnumerable<IProductSearchProvider> providers,
    IConfiguration configuration,
    IMemoryCache cache,
    ILogger<ProductSearchService> logger)
{
    public async Task<ProductOffer[]> FindAsync(string query, Budget budget, CancellationToken ct)
    {
        var words = Words(query);
        if (words.Count == 0) return [];
        var enabled = providers.Where(p => configuration.GetValue<bool>($"ProductSearch:{Key(p.Platform)}:Enabled")).ToArray();
        logger.LogInformation("[ProductSearch] Enabled providers: {Providers}", string.Join(", ", enabled.Select(p => p.Platform)));
        var results = await Task.WhenAll(enabled.Select(p => SearchOneAsync(p, query, ct)));
        var minMatch = Math.Max(1, (int)Math.Ceiling(words.Count * Math.Clamp(configuration.GetValue("ProductSearch:MinKeywordMatch", 0.6), 0.5, 1.0)));
        var best = new List<(ProductOffer Offer, int Match)>();
        for (var i = 0; i < enabled.Length; i++)
        {
            var valid = results[i].Where(o => o.Currency == "VND" && o.Price > 0 && SearchJson.Https(o.Url) is not null).ToArray();
            var withinBudget = valid.Where(o => budget.Includes(o.Price)).ToArray();
            var matched = withinBudget.Select(o => (Offer: o, Match: Words(o.Name).Count(words.Contains)))
                .Where(x => x.Match >= minMatch)
                .OrderByDescending(x => x.Match).ThenBy(x => x.Offer.Price)
                .DistinctBy(x => x.Offer.ExternalId ?? x.Offer.Url).ToArray();
            logger.LogInformation("[ProductSearch] {Platform}: mapped={Mapped}, valid={Valid}, budget={Budget}, matched={Matched}, requiredWords={Required}",
                enabled[i].Platform, results[i].Length, valid.Length, withinBudget.Length, matched.Length, minMatch);
            // Giữ kết quả tốt nhất của từng sàn, không để một sàn chiếm toàn bộ danh sách.
            best.AddRange(matched.Take(1));
        }
        return best.OrderByDescending(x => x.Match).ThenBy(x => x.Offer.Price).Select(x => x.Offer).ToArray();
    }

    private async Task<ProductOffer[]> SearchOneAsync(IProductSearchProvider provider, string query, CancellationToken ct)
    {
        var key = (typeof(ProductSearchService), provider.Platform, query.Trim());
        if (cache.TryGetValue(key, out ProductOffer[]? cached) && cached is not null)
        {
            logger.LogInformation("[ProductSearch] {Platform}: cache hit ({Count})", provider.Platform, cached.Length);
            return cached;
        }
        var watch = Stopwatch.StartNew();
        try
        {
            // HttpClient và cancellation token của request quản lý timeout; không áp 8s cho mọi sàn.
            var offers = await provider.FindAsync(query, ct);
            logger.LogInformation("[ProductSearch] {Platform}: {Count} mapped in {Elapsed}ms", provider.Platform, offers.Length, watch.ElapsedMilliseconds);
            var minutes = Math.Clamp(configuration.GetValue("SearchApi:CacheMinutes", 30), 0, 120);
            if (offers.Length > 0 && minutes > 0)
                cache.Set(key, offers, TimeSpan.FromMinutes(minutes));
            return offers;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("[ProductSearch] {Platform}: timeout after {Elapsed}ms", provider.Platform, watch.ElapsedMilliseconds);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or System.Text.Json.JsonException)
        {
            logger.LogWarning("[ProductSearch] {Platform}: failed ({Error})", provider.Platform, ex.GetType().Name);
        }
        return [];
    }

    private static string Key(string platform) => platform == "TikTok Shop" ? "TikTok" : platform;
    private static HashSet<string> Words(string value) =>
        Regex.Matches(GiftRules.Normalize(value), @"[a-z0-9]{2,}")
            .Select(m => m.Value)
            .Where(w => w is not ("cho" or "qua" or "tang" or "voi" or "loai" or "mau" or "cua"))
            .ToHashSet(StringComparer.Ordinal);
}
