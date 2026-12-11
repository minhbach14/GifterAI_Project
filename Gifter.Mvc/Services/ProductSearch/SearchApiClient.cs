using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace Gifter.Mvc.Services.ProductSearch;

public sealed class SearchApiClient(HttpClient http, IConfiguration configuration, ILogger<SearchApiClient> logger)
{
    public async Task<JsonElement[]> SearchAsync(string engine, string keyword,
        Dictionary<string, string?> parameters, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(keyword)) return [];
        var apiKey = configuration["SearchApi:ApiKey"]?.Trim();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            logger.LogWarning("[SearchAPI] {Engine}: missing SearchApi:ApiKey", engine);
            throw new HttpRequestException("SearchAPI key is missing.");
        }
        var endpoint = configuration["SearchApi:Endpoint"] ?? "https://www.searchapi.io/api/v1/search";
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var endpointUri) || endpointUri.Scheme != "https" ||
            !endpointUri.IsDefaultPort || endpointUri.UserInfo.Length != 0 ||
            endpointUri.Host is not ("www.searchapi.io" or "searchapi.io") || endpointUri.AbsolutePath != "/api/v1/search")
        {
            logger.LogWarning("[SearchAPI] {Engine}: invalid endpoint", engine);
            throw new HttpRequestException("Invalid SearchAPI endpoint.");
        }
        var query = new Dictionary<string, string?>(parameters) { ["engine"] = engine, ["q"] = keyword.Trim() };
        using var request = new HttpRequestMessage(HttpMethod.Get, QueryHelpers.AddQueryString(endpoint, query));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        logger.LogInformation("[SearchAPI] {Engine}: sending request", engine);
        using var response = await http.SendAsync(request, ct);
        logger.LogInformation("[SearchAPI] {Engine}: HTTP {Status}", engine, (int)response.StatusCode);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || root.TryGetProperty("error", out _) ||
            string.Equals(SearchJson.Text(SearchJson.Get(root, "search_metadata"), "status"), "Error", StringComparison.OrdinalIgnoreCase))
        {
            // Không ghi toàn bộ response hoặc key ra log.
            logger.LogWarning("[SearchAPI] {Engine}: API returned an error or invalid JSON shape", engine);
            throw new HttpRequestException("SearchAPI returned an error.");
        }
        var currency = SearchJson.Text(SearchJson.Get(root, "search_information"), "currency");
        if (!string.IsNullOrWhiteSpace(currency) && !currency.Equals("VND", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning("[SearchAPI] {Engine}: unexpected market currency", engine);
            return [];
        }
        var results = SearchJson.Get(root, "organic_results");
        if (results.ValueKind != JsonValueKind.Array)
        {
            logger.LogWarning("[SearchAPI] {Engine}: no organic_results array", engine);
            return [];
        }
        var products = results.EnumerateArray().Select(p => p.Clone()).ToArray();
        logger.LogInformation("[SearchAPI] {Engine}: raw={Count}", engine, products.Length);
        return products;
    }
}
