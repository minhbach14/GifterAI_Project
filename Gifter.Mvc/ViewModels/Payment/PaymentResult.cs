namespace Gifter.Mvc.ViewModels.Payment;

public sealed class PaymentResult
{
    public string MerchantId { get; set; } = "";
    public int OrderId { get; set; }
    public string TransactionRef { get; set; } = "";
    public long Amount { get; set; }
    public string Currency { get; set; } = "";
    public string Status { get; set; } = "";
    public long OccurredAt { get; set; }
    public string Signature { get; set; } = "";

    public string GetSigningData() => FormattableString.Invariant(
        $"RESULT|{MerchantId}|{OrderId}|{TransactionRef}|{Amount}|{Currency}|{Status}|{OccurredAt}");
}
