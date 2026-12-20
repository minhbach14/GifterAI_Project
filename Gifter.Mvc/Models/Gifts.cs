namespace Gifter.Mvc.Models;

public sealed record GuideInput(string? Recipient, string? Age, string? Occasion, string? Budget, string? Details);
public sealed record UserInput(string? Mode, string? Prompt, GuideInput? Guide);
public sealed record FindRequest(string? RequestId, string? ConversationId, string? PreviousMessageId, UserInput? UserInput);
public sealed record RefineRequest(string? ConversationId, string? MessageId, Dictionary<string, string>? Filters, string? RequestId = null);
public sealed record FeedbackRequest(string? ConversationId, string? MessageId, string? Rating);

public sealed record Budget(int Min, int? Max)
{
    public bool Includes(int price) => price >= Min && (Max is null || price <= Max);
    public Budget Intersect(Budget range) => new(
        Math.Max(Min, range.Min), Max is null ? range.Max : range.Max is null ? Max : Math.Min(Max.Value, range.Max.Value));
}

public sealed record GiftProfile(string Recipient, string RecipientLabel, string? Age, string Occasion, Budget Budget, string[] Interests);
public sealed record RefineOption(string Value, string Label);
public sealed record RefineQuestion(string Id, string Question, RefineOption[] Options);
public sealed record GiftPick(string ProductId, string Reason);
public sealed record GiftMessage(string Id, string Content);
public sealed record ResponseMeta(string Mode);
public sealed record SearchResult(
    string ConversationId, GiftProfile Profile, GiftMessage Message,
    ProductCard[] Products, GiftPick[] Ideas, RefineQuestion[] Questions, ResponseMeta Meta);

public sealed record SavedReply(string Prompt, SearchResult Result, string[] RankedProductIds);
public sealed record RatedReply(GiftProfile Profile, string[] SearchQueries, bool Useful);
