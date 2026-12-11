using System.Globalization;
using System.Text.Json;

namespace Gifter.Mvc.Services.ProductSearch;

internal static class SearchJson
{
    public static JsonElement Get(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var v) ? v : default;

    public static string? Text(JsonElement obj, string name)
    {
        var v = Get(obj, name);
        return v.ValueKind switch
        {
            JsonValueKind.String => v.GetString(),
            JsonValueKind.Number => v.GetRawText(),
            _ => null
        };
    }

    public static IEnumerable<JsonElement> Items(JsonElement array) =>
        array.ValueKind == JsonValueKind.Array ? array.EnumerateArray().ToArray() : [];

    public static decimal? Number(JsonElement obj, string name) =>
        decimal.TryParse(Text(obj, name), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : null;

    public static int? Vnd(JsonElement obj, string name, decimal divisor = 1)
    {
        var raw = Number(obj, name);
        if (raw is null || divisor < 1) return null;
        var amount = raw.Value / divisor;
        return amount > 0 && amount <= int.MaxValue && decimal.Truncate(amount) == amount ? (int)amount : null;
    }

    public static long? Count(JsonElement obj, string name) =>
        long.TryParse(Text(obj, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= 0 ? n : null;

    public static double? Rating(JsonElement obj, string name) =>
        Number(obj, name) is decimal n && n >= 0 && n <= 5 ? (double)n : null;

    public static string? Https(string? value, params string[] domains)
    {
        if (value is null || value.Length > 4000 ||
            !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length != 0)
            return null;
        if (domains.Length > 0 && !domains.Any(d =>
            uri.Host.Equals(d, StringComparison.OrdinalIgnoreCase) ||
            uri.Host.EndsWith("." + d, StringComparison.OrdinalIgnoreCase))) return null;
        return uri.AbsoluteUri;
    }

    public static string? Name(JsonElement obj, string field) =>
        Text(obj, field)?.Trim() is { Length: > 0 and <= 500 } name ? name : null;
}
