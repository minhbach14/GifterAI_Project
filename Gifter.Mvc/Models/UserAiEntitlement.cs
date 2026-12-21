namespace Gifter.Mvc.Models;

public sealed class UserAiEntitlement
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    // Null chỉ dành cho khoản tặng khi đăng ký, không tạo đơn hàng giả.
    public int? OrderItemId { get; set; }
    public OrderItem? OrderItem { get; set; }
    public int TotalCredits { get; set; }
    public int RemainingCredits { get; set; }
    public DateTime ActivatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAt { get; set; }
}
