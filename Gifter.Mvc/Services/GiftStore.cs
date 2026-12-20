using System.Text.Json;
using Gifter.Mvc.Data;
using Gifter.Mvc.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Services;

public sealed class GiftStore(GifterContext db)
{
    private IQueryable<GiftReply> RepliesFor(string owner, string conversation) =>
        db.GiftReplies.Where(row => row.OwnerId == owner && row.ConversationId == conversation
            && (row.UserId == null || !db.ChatConversations.Any(c =>
                c.UserId == row.UserId && c.Id == row.ConversationId && c.IsDeleted)));

    public async Task<SavedReply?> FindByRequestAsync(string owner, string conversation, string id, CancellationToken ct)
    {
        var row = await RepliesFor(owner, conversation).AsNoTracking()
            .FirstOrDefaultAsync(reply => reply.RequestId == id, ct);
        return row is null ? null : ReadReply(row);
    }

    public async Task<SavedReply?> FindByMessageAsync(string owner, string conversation, string id, CancellationToken ct)
    {
        var row = await RepliesFor(owner, conversation).AsNoTracking()
            .FirstOrDefaultAsync(reply => reply.Id == id, ct);
        return row is null ? null : ReadReply(row);
    }

    public async Task<SavedReply> SaveAsync(string owner, string requestId, SavedReply reply, CancellationToken ct, int? userId = null)
    {
        var entry = db.GiftReplies.Add(CreateEntity(owner, requestId, reply, DateTime.UtcNow, userId));
        try
        {
            await db.SaveChangesAsync(ct);
            return reply;
        }
        catch (DbUpdateException exception) when (exception.InnerException is
                SqliteException { SqliteExtendedErrorCode: 1555 or 2067 })
        {
            entry.State = EntityState.Detached;
            var existing = await FindByRequestAsync(owner, reply.Result.ConversationId, requestId, ct);
            if (existing is not null)
                return existing;
            throw;
        }
    }

    public async Task<bool> RateAsync(string owner, string conversation, string messageId, string? rating, CancellationToken ct)
    {
        DateTime? ratedAt = rating is null ? null : DateTime.UtcNow;
        var rows = await RepliesFor(owner, conversation).Where(row => row.Id == messageId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.Rating, rating)
                .SetProperty(row => row.RatedAt, ratedAt), ct);
        return rows > 0;
    }

    public async Task<List<RatedReply>> RecentFeedbackAsync(CancellationToken ct)
    {
        var rows = await db.GiftReplies.AsNoTracking()
            .Where(row => row.Rating != null && row.Mode == GiftAdvisor.Mode
                && (row.UserId == null || !db.ChatConversations.Any(c =>
                    c.UserId == row.UserId && c.Id == row.ConversationId && c.IsDeleted)))
            .OrderByDescending(row => row.RatedAt).ThenBy(row => row.Id)
            .Take(200)
            .Select(row => new { row.DetailsJson, row.Rating })
            .ToListAsync(ct);

        return rows.Select(row =>
        {
            var details = ReadDetails(row.DetailsJson);
            return new RatedReply(details.Profile,
                details.Products.Take(3).Select(product => product.SearchQuery).OfType<string>().ToArray(), row.Rating == "useful");
        }).ToList();
    }

    internal static GiftReply CreateEntity(string owner, string requestId, SavedReply reply, DateTime createdAt, int? userId = null)
    {
        var result = reply.Result;
        return new GiftReply
        {
            Id = result.Message.Id,
            OwnerId = owner,
            UserId = userId,
            ConversationId = result.ConversationId,
            RequestId = requestId,
            CreatedAt = createdAt,
            Prompt = reply.Prompt,
            Answer = result.Message.Content,
            Mode = result.Meta.Mode,
            DetailsJson = JsonSerializer.Serialize(
                new ReplyDetails(result.Profile, result.Products, result.Ideas, result.Questions, reply.RankedProductIds),
                JsonSerializerOptions.Web)
        };
    }

    internal static SavedReply ReadReply(GiftReply row)
    {
        var details = ReadDetails(row.DetailsJson);
        return new SavedReply(row.Prompt, new SearchResult(row.ConversationId, details.Profile,
            new GiftMessage(row.Id, row.Answer), details.Products, details.Ideas, details.Questions,
            new ResponseMeta(row.Mode)), details.RankedProductIds);
    }

    private static ReplyDetails ReadDetails(string json) =>
        JsonSerializer.Deserialize<ReplyDetails>(json, JsonSerializerOptions.Web)
        ?? throw new InvalidDataException("The saved gift reply is missing its details.");

    private sealed record ReplyDetails(GiftProfile Profile, ProductCard[] Products, GiftPick[] Ideas,
        RefineQuestion[] Questions, string[] RankedProductIds);
}
