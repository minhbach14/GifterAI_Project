namespace Gifter.Mvc.Models;

// Preserve existing OrderStatus and PaymentStatus numeric values.
public enum PaymentEnvironment { Legacy = 0, Sandbox = 1, Production = 2 }
public enum TransactionStatus { Pending = 0, Succeeded = 1, Failed = 2, Cancelled = 3, Review = 4, DuplicatePaid = 5 }

public sealed class PaymentTransaction
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public string Reference { get; set; } = "";
    public long Amount { get; set; } // VND, not multiplied by 100
    public string MerchantCode { get; set; } = "";
    public string GatewayCreatedDate { get; set; } = "";
    public string? GatewayTransactionId { get; set; }
    public string? BankCode { get; set; }
    public string? ResponseCode { get; set; }
    public string? GatewayStatus { get; set; }
    public string? Note { get; set; }
    public TransactionStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
}
