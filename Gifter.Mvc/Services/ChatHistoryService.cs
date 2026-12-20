using Gifter.Mvc.Data;
using Gifter.Mvc.Models;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Services;

public sealed record ChatListItem(string Id, string Title, DateTime UpdatedAt);
public sealed record ChatTurn(string Prompt, SearchResult Result, string? Rating);
public sealed class ConversationDeletedException : Exception { }

public sealed class ChatHistoryService(GifterContext db)
{
    private IQueryable<ChatConversation> ForUser(int userId)
        => db.ChatConversations.Where(c => c.UserId == userId && !c.IsDeleted);

    public Task<List<ChatListItem>> ListAsync(int userId, CancellationToken ct)
        => ForUser(userId).AsNoTracking().OrderByDescending(c => c.UpdatedAt)
            .Take(100).Select(c => new ChatListItem(c.Id, c.Title, c.UpdatedAt)).ToListAsync(ct);

    public async Task<List<ChatTurn>?> ReadAsync(int userId, string id, CancellationToken ct)
    {
        if (!await ForUser(userId).AnyAsync(c => c.Id == id, ct)) return null;
        var rows = await db.GiftReplies.AsNoTracking()
            .Where(r => r.UserId == userId && r.ConversationId == id)
            .OrderBy(r => r.CreatedAt).ThenBy(r => r.Id).ToListAsync(ct);
        return rows.Select(r => new ChatTurn(r.Prompt, GiftStore.ReadReply(r).Result, r.Rating)).ToList();
    }

    public Task<bool> IsDeletedAsync(int userId, string id, CancellationToken ct)
        => db.ChatConversations.AnyAsync(c => c.UserId == userId && c.Id == id && c.IsDeleted, ct);

    // Gọi trong cùng transaction với lưu GiftReply; không thay đổi title do user đặt.
    public async Task TouchAsync(int userId, string id, string firstPrompt, CancellationToken ct)
    {
        var chat = await db.ChatConversations.FirstOrDefaultAsync(c => c.UserId == userId && c.Id == id, ct);
        if (chat?.IsDeleted == true) throw new ConversationDeletedException();
        if (chat is null)
        {
            var title = firstPrompt.Trim();
            db.ChatConversations.Add(new ChatConversation
            {
                UserId = userId, Id = id, Title = title.Length > 80 ? title[..80] : title
            });
        }
        else chat.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> RenameAsync(int userId, string id, string title, CancellationToken ct)
        => await ForUser(userId).Where(c => c.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Title, title), ct) == 1;

    public async Task<bool> DeleteAsync(int userId, string id, CancellationToken ct)
        => await ForUser(userId).Where(c => c.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, true), ct) == 1;
}
