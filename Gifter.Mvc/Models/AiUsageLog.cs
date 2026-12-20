namespace Gifter.Mvc.Models;

public enum AiUsageStatus { Reserved, Succeeded, Failed }

public sealed class AiUsageLog
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public int UserAiEntitlementId { get; set; }
    public UserAiEntitlement Entitlement { get; set; } = null!;
    public string RequestKey { get; set; } = "";
    public AiUsageStatus Status { get; set; }
    public int AttemptCount { get; set; } = 1;
    public string? ResultJson { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
