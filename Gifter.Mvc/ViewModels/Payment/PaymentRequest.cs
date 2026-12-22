namespace Gifter.Mvc.ViewModels.Payment;

public sealed class PaymentRequest
{
    public string MerchantId { get; set; } = "";
    public int OrderId { get; set; }
    public string TransactionRef { get; set; } = "";
    public long Amount { get; set; }
    public string Currency { get; set; } = "";
    public long ExpiresAt { get; set; }
    public string Signature { get; set; } = "";

    public string GetSigningData() => FormattableString.Invariant(
        $"REQUEST|{MerchantId}|{OrderId}|{TransactionRef}|{Amount}|{Currency}|{ExpiresAt}");
}
