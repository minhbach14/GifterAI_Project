namespace Gifter.Mvc.Options;

public sealed class PaymentOptions
{
    public bool Enabled { get; set; }
    public string MerchantId { get; set; } = "GIFTER";
    public string Currency { get; set; } = "VND";
    public int ExpiryMinutes { get; set; } = 15;
    public string Secret { get; set; } = "";
}
