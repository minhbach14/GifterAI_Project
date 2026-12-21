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
    // Trang Khám phá được render trên máy chủ nên không chờ một sàn chậm quá lâu.
    private static readonly TimeSpan ExploreTimeout = TimeSpan.FromSeconds(25);

    // Lọc và chuyển trang gọi lại cùng từ khóa; giữ kết quả ngắn hạn để không chờ lại sàn vừa lỗi.
    private static readonly TimeSpan ExploreCacheTime = TimeSpan.FromMinutes(2);

    public IReadOnlyList<string> EnabledPlatforms => EnabledProviders().Select(p => p.Platform).ToArray();

    // Trang Khám phá: giữ mọi sản phẩm phù hợp của từng sàn thay vì một sản phẩm tốt nhất.
    // matchText rỗng hoặc không có từ khóa đáng kể thì giữ nguyên kết quả sàn trả về.
    public async Task<ExploreSearchResult> SearchAllAsync(string query, string matchText, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query)) return new([], []);
        var enabled = EnabledProviders();
        var key = (nameof(SearchAllAsync), query.Trim(), string.Join(',', enabled.Select(p => p.Platform)));
        if (!cache.TryGetValue(key, out ProductOffer[][]? results) || results is null)
        {
            results = await Task.WhenAll(enabled.Select(p => SearchWithTimeoutAsync(p, query, ct)));
            if (results.Any(offers => offers.Length > 0))
                cache.Set(key, results, ExploreCacheTime);
        }
        var words = Words(matchText);
        var minMatch = words.Count == 0 ? 0 : MinMatch(words.Count);
        // Xen kẽ các sàn theo thứ hạng để trang đầu không chỉ có một sàn.
        var matched = results
            .SelectMany(offers => Valid(offers)
                .Select(o => (Offer: o, Match: Words(o.Name).Count(words.Contains)))
                .Where(x => x.Match >= minMatch)
                .DistinctBy(x => x.Offer.ExternalId ?? x.Offer.Url)
                .Select((x, rank) => (x.Offer, x.Match, Rank: rank)))
            .OrderByDescending(x => x.Match).ThenBy(x => x.Rank)
            .Select(x => x.Offer).ToArray();
        return new(matched, enabled.Where((_, i) => results[i].Length == 0).Select(p => p.Platform).ToArray());
    }

    private async Task<ProductOffer[]> SearchWithTimeoutAsync(IProductSearchProvider provider, string query, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(ExploreTimeout);
        try
        {
            return await SearchOneAsync(provider, query, timeout.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("[ProductSearch] {Platform}: explore timeout", provider.Platform);
            return [];
        }
    }

    public async Task<ProductOffer[]> FindAsync(string query, Budget budget, CancellationToken ct)
    {
        var words = Words(query);
        if (words.Count == 0) return [];
        var enabled = EnabledProviders();
        logger.LogInformation("[ProductSearch] Enabled providers: {Providers}", string.Join(", ", enabled.Select(p => p.Platform)));
        var results = await Task.WhenAll(enabled.Select(p => SearchOneAsync(p, query, ct)));
        var minMatch = MinMatch(words.Count);
        var best = new List<(ProductOffer Offer, int Match)>();
        for (var i = 0; i < enabled.Length; i++)
        {
            var valid = Valid(results[i]).ToArray();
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

    private IProductSearchProvider[] EnabledProviders() =>
        providers.Where(p => configuration.GetValue<bool>($"ProductSearch:{Key(p.Platform)}:Enabled")).ToArray();

    private int MinMatch(int wordCount) =>
        Math.Max(1, (int)Math.Ceiling(wordCount * Math.Clamp(configuration.GetValue("ProductSearch:MinKeywordMatch", 0.6), 0.5, 1.0)));

    private static IEnumerable<ProductOffer> Valid(IEnumerable<ProductOffer> offers) =>
        offers.Where(o => o.Currency == "VND" && o.Price > 0 && SearchJson.Https(o.Url) is not null);

    private static string Key(string platform) => platform == "TikTok Shop" ? "TikTok" : platform;
    private static HashSet<string> Words(string value) =>
        Regex.Matches(GiftRules.Normalize(value), @"[a-z0-9]{2,}")
            .Select(m => m.Value)
            .Where(w => w is not ("cho" or "qua" or "tang" or "voi" or "loai" or "mau" or "cua"))
            .ToHashSet(StringComparer.Ordinal);
}

// EmptyPlatforms: sàn đang bật nhưng không trả về sản phẩm nào (lỗi, quá thời gian hoặc không có hàng).
public sealed record ExploreSearchResult(ProductOffer[] Offers, string[] EmptyPlatforms);
