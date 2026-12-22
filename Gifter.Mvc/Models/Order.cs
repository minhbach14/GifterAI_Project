namespace Gifter.Mvc.Models;

public enum OrderStatus { Pending, Completed, Cancelled }
public enum PaymentStatus { Unpaid, Paid }

public sealed class Order
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public string CheckoutToken { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Email { get; set; } = "";
    public long Total { get; set; } // VND, số nguyên; tổng dùng long tránh tràn
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Unpaid;
    public PaymentEnvironment PaymentEnvironment { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PaidAt { get; set; }
    public List<OrderItem> Items { get; set; } = [];
}
