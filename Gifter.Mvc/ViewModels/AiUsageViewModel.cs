using Gifter.Mvc.Models;

namespace Gifter.Mvc.ViewModels;

public sealed record AiUsageViewModel(
    List<UserAiEntitlement> Entitlements, List<AiUsageLog> Logs);
