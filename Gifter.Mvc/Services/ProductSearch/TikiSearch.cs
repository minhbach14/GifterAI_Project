using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Gifter.Mvc.Models;

namespace Gifter.Mvc.Services.ProductSearch;

public sealed partial class TikiSearch(
    HttpClient http,
    ILogger<TikiSearch> logger
) : IProductSearchProvider
{
    private static readonly Uri Tiki = new("https://tiki.vn/");

    public string Platform => "Tiki";

    // Tiếp nhận từ khóa tìm kiếm
    public Task<ProductOffer[]> FindAsync(
        string query,
        CancellationToken ct)
        => string.IsNullOrWhiteSpace(query)
            ? Task.FromResult(Array.Empty<ProductOffer>())
            : LoadAsync(query, ct);

    // Gửi HTTP Request và lấy dữ liệu sản phẩm từ Tiki
    private async Task<ProductOffer[]> LoadAsync(
        string query,
        CancellationToken ct)
    {
        try
        {
            using var response = await GetPageAsync(
                "search?q=" + Uri.EscapeDataString(query), ct);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Tiki search HTTP {Status}",
                    (int)response.StatusCode);

                return [];
            }

            // Đọc nội dung HTML
            var html = await response.Content.ReadAsStringAsync(ct);

            // Tìm dữ liệu JSON trong __NEXT_DATA__
            var match = PageData().Match(html);

            if (!match.Success)
            {
                logger.LogWarning(
                    "Tiki search page has no __NEXT_DATA__.");

                return [];
            }

            // Phân tích cấu trúc JSON
            using var page = JsonDocument.Parse(
                match.Groups[1].Value);

            if (!Property(page.RootElement, "props", out var props)
                || !Property(props, "initialState", out var state)
                || !Property(state, "catalog", out var catalog)
                || !Property(catalog, "data", out var data)
                || data.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            // Chuyển dữ liệu sang ProductOffer
            return data.EnumerateArray()
                .Select(ReadOffer)
                .OfType<ProductOffer>()
                .DistinctBy(offer => offer.Url)
                .Take(24)
                .ToArray();
        }

        // Xử lý Timeout
        catch (OperationCanceledException)
            when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Tiki search timed out.");
        }

        // Xử lý lỗi kết nối hoặc đọc dữ liệu
        catch (Exception exception)
            when (exception is HttpRequestException
                or IOException
                or JsonException
                or RegexMatchTimeoutException)
        {
            logger.LogWarning(
                "Tiki search is unavailable ({Error}).",
                exception.GetType().Name);
        }

        return [];
    }

    // Với từ khóa phổ biến, Tiki chuyển hướng sang trang danh mục (ví dụ /nen-thom/c8224).
    // Chỉ đi theo một lần và chỉ trong tiki.vn.
    private async Task<HttpResponseMessage> GetPageAsync(
        string path,
        CancellationToken ct)
    {
        var response = await http.GetAsync(path, ct);

        if (response.StatusCode is not (HttpStatusCode.MovedPermanently or HttpStatusCode.Found)
            || response.Headers.Location is not { } location
            || !Uri.TryCreate(Tiki, location, out var target)
            || !OnHost(target, "tiki.vn"))
        {
            return response;
        }

        response.Dispose();
        return await http.GetAsync(target, ct);
    }

    // Đọc và chuẩn hóa thông tin từng sản phẩm
    private static ProductOffer? ReadOffer(JsonElement value)
    {
        // Kiểm tra tình trạng hàng, giá, tên và URL
        if (!Property(value, "availability", out var availability)
            || availability.ValueKind != JsonValueKind.Number
            || !availability.TryGetInt32(out var available)
            || available != 1

            || !Property(value, "price", out var price)
            || price.ValueKind != JsonValueKind.Number
            || !price.TryGetInt32(out var amount)
            || amount <= 0

            || Text(value, "name")
                is not { Length: > 0 and <= 500 } name

            || Text(value, "url_path")
                is not { Length: > 0 and <= 1400 } path

            || !Uri.TryCreate(Tiki, path, out var url)
            || !OnHost(url, "tiki.vn")
            || !ProductPath().IsMatch(url.AbsolutePath))
        {
            return null;
        }

        // Kiểm tra URL hình ảnh
        var photo = Uri.TryCreate(
                Text(value, "thumbnail_url"),
                UriKind.Absolute,
                out var image)
            && OnHost(image, "salt.tikicdn.com")
                ? image.AbsoluteUri
                : null;

        // Chuẩn hóa tên sản phẩm
        var decodedName = WebUtility.HtmlDecode(name).Trim();

        if (string.IsNullOrWhiteSpace(decodedName))
            return null;

        // Mapping sang Model dùng chung
        return new ProductOffer(
            Name: decodedName,
            Price: amount,
            Url: url.AbsoluteUri,
            ImageUrl: photo,
            Platform: "Tiki"
        );
    }

    // Kiểm tra URL thuộc tên miền được cho phép
    private static bool OnHost(Uri url, string host)
        => url.Scheme == Uri.UriSchemeHttps
            && url.IsDefaultPort
            && url.UserInfo.Length == 0
            && url.Host == host;

    // Truy xuất thuộc tính JSON an toàn
    private static bool Property(
        JsonElement value,
        string key,
        out JsonElement property)
    {
        property = default;

        return value.ValueKind == JsonValueKind.Object
            && value.TryGetProperty(key, out property);
    }

    // Đọc giá trị dạng chuỗi
    private static string? Text(JsonElement value, string key)
        => Property(value, key, out var property)
            && property.ValueKind == JsonValueKind.String
                ? property.GetString()
                : null;

    // Regex trích xuất JSON từ HTML
    [GeneratedRegex(
        """<script\b[^>]*\bid=["']__NEXT_DATA__["'][^>]*>(.*?)</script\s*>""",
        RegexOptions.Singleline | RegexOptions.IgnoreCase,
        500)]
    private static partial Regex PageData();

    // Regex kiểm tra đường dẫn trang sản phẩm Tiki
    [GeneratedRegex(
        @"-p[0-9]+\.html$",
        RegexOptions.CultureInvariant)]
    private static partial Regex ProductPath();
}