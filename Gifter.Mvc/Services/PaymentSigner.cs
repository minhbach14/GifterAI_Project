using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Gifter.Mvc.Options;

namespace Gifter.Mvc.Services;

// Secret stays server-side. Missing configuration disables payment, not the website.
public sealed class PaymentSigner(IOptions<PaymentOptions> options)
{
    private readonly byte[] secret = Encoding.UTF8.GetBytes(options.Value.Secret ?? "");
    public bool IsConfigured => secret.Length >= 32;

    public string Sign(string data)
    {
        if (!IsConfigured) throw new InvalidOperationException("Payment:Secret phải có ít nhất 32 byte.");
        return Convert.ToHexString(HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(data))).ToLowerInvariant();
    }

    public bool Verify(string data, string? signature)
    {
        if (!IsConfigured || signature is null || signature.Length != 64) return false;
        try
        {
            return CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(Sign(data)), Convert.FromHexString(signature));
        }
        catch (FormatException) { return false; }
    }
}
