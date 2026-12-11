using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Gifter.Mvc.Models;
using Gifter.Mvc.ViewModels;
using Gifter.Mvc.Services.ProductSearch;

namespace Gifter.Mvc.Services;

public sealed partial class GiftAdvisor(GiftStore store, GeminiClient gemini, ProductSearchService search)
{
    public const string Mode = "gemini-live";
    private const int MaxCards = 5;
    private static readonly string[] Illustrations =
        ["kitchen", "garden", "reading", "general", "music", "travel", "creative", "home", "relaxation"];

    public async Task<SavedReply> RecommendAsync(
        string conversationId, UserInput input, SavedReply? previous, CancellationToken ct)
    {
        var (profile, ai, cards) = await GenerateAsync(input, previous?.Result.Profile, [], null, ct);
        var ideas = cards.Take(3).Select(card => new GiftPick(card.Id, card.Description)).ToArray();
        var result = new SearchResult(conversationId, profile,
            new GiftMessage(Guid.NewGuid().ToString("N"), ShortText(ai.Intro, 800) ?? "Bạn có thể kể thêm về người nhận."),
            cards, ideas, BuildQuestions(ai.Questions), new ResponseMeta(Mode));
        return new SavedReply(input.Prompt?.Trim() ?? "", result, cards.Select(card => card.Id).ToArray());
    }

    public async Task<ProductCard[]> RefineAsync(SavedReply reply, IReadOnlyDictionary<string, string> filters, CancellationToken ct)
    {
        if (filters.Values.All(value => value == "any"))
            return reply.Result.Products;

        var refinements = reply.Result.Questions
            .SelectMany(question => question.Options
                .Where(option => option.Value != "any" && option.Value == filters.GetValueOrDefault(question.Id))
                .Select(option => question.Question + " " + option.Label))
            .ToArray();
        var budget = reply.Result.Profile.Budget;
        foreach (var refinement in refinements)
        {
            if (GiftRules.ExplicitBudget(new UserInput("describe", refinement, null)) is { } range)
                budget = budget.Intersect(range);
        }
        if (budget.Max is int max && budget.Min > max)
            return [];

        var input = new UserInput("describe", reply.Prompt, null);
        var (_, _, cards) = await GenerateAsync(input, reply.Result.Profile, refinements, budget, ct);
        return cards;
    }

    private async Task<(GiftProfile Profile, GeminiReply Reply, ProductCard[] Cards)> GenerateAsync(
        UserInput input, GiftProfile? previous, string[] refinements, Budget? budgetOverride, CancellationToken ct)
    {
        var baseline = GiftRules.Baseline(input, previous);
        if (budgetOverride is not null)
            baseline = baseline with { Budget = budgetOverride };
        var feedback = await store.RecentFeedbackAsync(ct);
        var ai = await gemini.SuggestAsync(input, baseline, previous, refinements, FeedbackScores(baseline, feedback), ct);
        var profile = MergeProfile(input, baseline, ai.Profile!, budgetOverride);
        var signals = FeedbackScores(profile, feedback);
        var ideas = (ai.Ideas ?? []).OfType<GeminiIdea>().Select(PrepareIdea).OfType<PreparedIdea>()
            .DistinctBy(idea => GiftRules.Normalize(idea.Query)).Take(MaxCards)
            .Select((idea, index) => new { Idea = idea, Score = -index + signals.GetValueOrDefault(GiftRules.Normalize(idea.Query)) * 0.5 })
            .OrderByDescending(item => item.Score).Select(item => item.Idea).ToArray();
        var offers = await Task.WhenAll(ideas.Select(idea => search.FindAsync(idea.Query, profile.Budget, ct)));
        var cards = ideas.Select((idea, index) =>
            MakeCard(idea, offers[index], profile.Budget)).ToArray();
        return (profile, ai, cards);
    }

    private static PreparedIdea? PrepareIdea(GeminiIdea idea)
    {
        if (ShortText(idea.Name, 100) is not { } name || ShortText(idea.Reason, 260) is not { } reason
            || ShortText(idea.SearchQuery, 90) is not { } query || !SearchTerm().IsMatch(query))
            return null;

        var illustration = Array.IndexOf(Illustrations, idea.Illustration);
        var keywords = (idea.Keywords ?? []).Select(keyword => ShortText(keyword, 30)).OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(3).ToArray();
        return new PreparedIdea(name, ShortText(idea.Category, 45) ?? "Quà tặng", reason, query, keywords,
            illustration >= 0 ? illustration : 3, idea.EstimatedPrice);
    }

    private static ProductCard MakeCard(PreparedIdea idea, ProductOffer[] offers, Budget budget)
    {
        var offer = offers.FirstOrDefault();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(GiftRules.Normalize(idea.Query)));
        var id = "gift-" + Convert.ToHexString(hash.AsSpan(0, 12)).ToLowerInvariant();
        int? estimate = idea.EstimatedPrice is > 0 && budget.Includes(idea.EstimatedPrice.Value) ? idea.EstimatedPrice : null;
        return new ProductCard(id, offer?.Name ?? idea.Name, idea.Category, offer?.Price ?? estimate, "VND",
            idea.Keywords, idea.Reason, idea.Illustration, offer?.Platform ?? "Tiki",
            offer?.Url ?? "https://tiki.vn/search?q=" + Uri.EscapeDataString(idea.Query),
            offer is null ? "search" : "product", idea.Reason, offer?.ImageUrl, idea.Name, idea.Query, offers.Select(ProductOfferViewModel.From).ToArray());
    }

    private static RefineQuestion[] BuildQuestions(GeminiQuestion[]? proposed)
    {
        var questions = new List<RefineQuestion>();
        foreach (var item in (proposed ?? []).OfType<GeminiQuestion>())
        {
            if (ShortText(item.Text, 150) is not { } question || questions.Any(q => q.Question == question))
                continue;

            var labels = (item.Options ?? []).Select(option => ShortText(option, 60)).OfType<string>()
                .Where(label => GiftRules.Normalize(label) is not ("linh hoat" or "khong gioi han" or "tuy y"))
                .Distinct(StringComparer.OrdinalIgnoreCase).Take(4).ToArray();
            if (labels.Length < 2)
                continue;

            var options = labels.Select((label, index) => new RefineOption($"option-{index + 1}", label));
            questions.Add(new RefineQuestion($"question-{questions.Count + 1}", question,
                [new RefineOption("any", "Linh hoạt"), .. options]));
            if (questions.Count == 3)
                break;
        }
        return questions.ToArray();
    }

    private static GiftProfile MergeProfile(UserInput input, GiftProfile baseline, GeminiProfile candidate, Budget? budgetOverride)
    {
        var guide = input.Mode == "guide" ? input.Guide : null;
        var recipient = guide?.Recipient ?? Known(candidate.Recipient, GiftRules.Recipients) ?? baseline.Recipient;
        var label = recipient == "other" ? ShortText(candidate.RecipientLabel, 48) : GiftRules.Recipients[recipient];
        var age = !string.IsNullOrEmpty(guide?.Age) ? baseline.Age : ShortText(candidate.Age, 32) ?? baseline.Age;
        var occasion = guide?.Occasion ?? Known(candidate.Occasion, GiftRules.Occasions) ?? baseline.Occasion;
        var interests = (candidate.Interests ?? []).Where(value => value is not null && GiftRules.Interests.ContainsKey(value))
            .Distinct().ToArray();
        var inferredBudget = candidate.Budget is { Min: >= 0 and <= 1000000000, Max: null or (>= 0 and <= 1000000000) } valid
            && (valid.Max is null || valid.Min <= valid.Max) ? valid : null;

        return new GiftProfile(recipient, label ?? baseline.RecipientLabel, age, occasion,
            budgetOverride ?? GiftRules.ExplicitBudget(input) ?? inferredBudget ?? baseline.Budget,
            interests.Length > 0 ? interests : baseline.Interests);
    }

    private static string? Known(string? value, IReadOnlyDictionary<string, string> values) =>
        value is not null && values.ContainsKey(value) ? value : null;

    private static string? ShortText(string? text, int maxLength) =>
        string.IsNullOrWhiteSpace(text) ? null : string.Concat(text.Trim().EnumerateRunes().Take(maxLength));

    private static Dictionary<string, double> FeedbackScores(GiftProfile profile, IEnumerable<RatedReply> feedback)
    {
        var votes = new Dictionary<string, (double Score, double Weight)>();
        foreach (var reply in feedback)
        {
            var similarity = profile.Interests.Intersect(reply.Profile.Interests).Any() ? 2 : 0;
            if (profile.Recipient != "other" && profile.Recipient == reply.Profile.Recipient)
                similarity++;
            if (profile.Occasion != "just-because" && profile.Occasion == reply.Profile.Occasion)
                similarity++;
            if (similarity == 0)
                continue;

            for (var i = 0; i < reply.SearchQueries.Length; i++)
            {
                var query = GiftRules.Normalize(reply.SearchQueries[i]);
                var weight = similarity / (i + 1.0);
                var vote = votes.GetValueOrDefault(query);
                votes[query] = (vote.Score + (reply.Useful ? weight : -weight), vote.Weight + weight);
            }
        }

        return votes.OrderByDescending(entry => entry.Value.Weight).Take(16).ToDictionary(entry => entry.Key,
            entry => Math.Round(4 * entry.Value.Score / (4 + entry.Value.Weight), 2));
    }

    [GeneratedRegex(@"\A[\p{L}\p{M}0-9][\p{L}\p{M}0-9 &+()\-]{1,89}\z", RegexOptions.CultureInvariant)]
    private static partial Regex SearchTerm();

    private sealed record PreparedIdea(string Name, string Category, string Reason, string Query, string[] Keywords,
        int Illustration, int? EstimatedPrice);
}
