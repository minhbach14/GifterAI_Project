namespace Gifter.Mvc.Models;

public sealed class GiftReply
{
    public string Id { get; set; } = "";
    public int? UserId { get; set; }
    public AppUser? User { get; set; }
    public string OwnerId { get; set; } = "";
    public string ConversationId { get; set; } = "";
    public string RequestId { get; set; } = "";
    public string Prompt { get; set; } = "";
    public string Answer { get; set; } = "";
    public string Mode { get; set; } = "";
    public string DetailsJson { get; set; } = "";
    public string? Rating { get; set; }
    public DateTime? RatedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}
