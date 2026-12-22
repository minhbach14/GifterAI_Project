using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace Gifter.Mvc.Services;

public static class VnPayProtocol
{
    public const string Gateway = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html";
    public const string QueryGateway = "https://sandbox.vnpayment.vn/merchant_webapi/api/transaction";
    public static string VietnamTime(DateTime utc) => utc.AddHours(7).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
    public static string Canonical(IEnumerable<KeyValuePair<string,string>> values) =>
        string.Join("&", values.Where(p => p.Key != "vnp_SecureHash" && p.Key != "vnp_SecureHashType" && !string.IsNullOrEmpty(p.Value))
            .OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => WebUtility.UrlEncode(p.Key) + "=" + WebUtility.UrlEncode(p.Value)));
    public static string Sign(string secret, string data) =>
        Convert.ToHexString(HMACSHA512.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(data))).ToLowerInvariant();
    public static bool Verify(string secret, string data, string? signature)
    {
        if (string.IsNullOrEmpty(signature) || signature.Length != 128) return false;
        try { return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(Sign(secret, data)), Convert.FromHexString(signature)); }
        catch (FormatException) { return false; }
    }
    public static Dictionary<string,string>? ReadQuery(IQueryCollection query)
    {
        var values = new Dictionary<string,string>(StringComparer.Ordinal);
        foreach (var pair in query)
        {
            if (!pair.Key.StartsWith("vnp_", StringComparison.Ordinal)) continue;
            if (pair.Value.Count != 1 || pair.Value[0] is not string value || value.Length > 2048 || !values.TryAdd(pair.Key,value)) return null;
        }
        return values;
    }
}
