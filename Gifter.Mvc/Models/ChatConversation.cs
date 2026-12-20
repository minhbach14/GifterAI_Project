namespace Gifter.Mvc.Models;

public sealed class ChatConversation
{
    // Composite key (UserId, Id): ID hội thoại do frontend sinh.
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    // Xóa logic: ẩn khỏi lịch sử và ngăn yêu cầu đang chạy mở lại hội thoại.
    public bool IsDeleted { get; set; }
}
