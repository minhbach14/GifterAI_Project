using Gifter.Mvc.Models;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Data;

public abstract class GifterContext(DbContextOptions options) : DbContext(options)
{
    public DbSet<GiftReply> GiftReplies => Set<GiftReply>();
    public DbSet<AiPackage> AiPackages => Set<AiPackage>();
    public DbSet<BlogCategory> BlogCategories => Set<BlogCategory>();
    public DbSet<BlogPost> BlogPosts => Set<BlogPost>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<UserAiEntitlement> UserAiEntitlements => Set<UserAiEntitlement>();
    public DbSet<AiUsageLog> AiUsageLogs => Set<AiUsageLog>();
    public DbSet<ChatConversation> ChatConversations => Set<ChatConversation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Gift Replies
        var replies = modelBuilder.Entity<GiftReply>();
        replies.Property(r => r.Id).HasMaxLength(80).IsUnicode(false);
        replies.Property(r => r.OwnerId).HasMaxLength(32).IsUnicode(false);
        replies.Property(r => r.ConversationId).HasMaxLength(80).IsUnicode(false);
        replies.Property(r => r.RequestId).HasMaxLength(80).IsUnicode(false);
        replies.Property(r => r.Prompt).HasMaxLength(1500);
        replies.Property(r => r.Answer).HasMaxLength(2000);
        replies.Property(r => r.Mode).HasMaxLength(16).IsUnicode(false);
        replies.Property(r => r.Rating).HasMaxLength(10).IsUnicode(false);
        replies.HasIndex(r => new { r.OwnerId, r.ConversationId, r.RequestId }).IsUnique();
        replies.HasIndex(r => r.RatedAt);
        replies.ToTable(table => table.HasCheckConstraint("CK_GiftReplies_Rating", "[Rating] IS NULL OR [Rating] IN ('useful', 'unhelpful')"));

        // Lịch sử tài khoản
        replies.HasOne(r => r.User).WithMany().HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        replies.HasIndex(r => new { r.UserId, r.ConversationId, r.CreatedAt });
        var chats = modelBuilder.Entity<ChatConversation>();
        chats.HasKey(c => new { c.UserId, c.Id });
        chats.Property(c => c.Id).HasMaxLength(80);
        chats.Property(c => c.Title).HasMaxLength(100);
        chats.HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        chats.HasIndex(c => new { c.UserId, c.IsDeleted, c.UpdatedAt });

        // Đơn hàng và quyền AI
        var orders = modelBuilder.Entity<Order>();
        orders.Property(o => o.Code).HasMaxLength(40);
        orders.Property(o => o.CheckoutToken).HasMaxLength(32);
        orders.Property(o => o.CustomerName).HasMaxLength(100);
        orders.Property(o => o.Email).HasMaxLength(100);
        orders.HasIndex(o => o.Code).IsUnique();
        orders.HasIndex(o => new { o.UserId, o.CheckoutToken }).IsUnique();
        orders.HasOne(o => o.User).WithMany().HasForeignKey(o => o.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        var payments = modelBuilder.Entity<PaymentTransaction>();
        payments.HasOne(p => p.Order).WithMany().HasForeignKey(p => p.OrderId).OnDelete(DeleteBehavior.Restrict);
        payments.Property(p => p.Reference).HasMaxLength(32);
        payments.HasIndex(p => p.Reference).IsUnique();
        payments.HasIndex(p => p.GatewayTransactionId).IsUnique();
        payments.HasIndex(p => p.OrderId).IsUnique().HasFilter("[Status] = 0");
        payments.HasIndex(p => p.CreatedAt);
        payments.ToTable(t => t.HasCheckConstraint("CK_PaymentTransactions_Amount", "[Amount] > 0"));
        orders.HasIndex(o => new { o.PaymentEnvironment, o.PaidAt });
        var items = modelBuilder.Entity<OrderItem>();
        items.Ignore(i => i.LineTotal);
        items.Property(i => i.PackageName).HasMaxLength(100);
        items.HasOne(i => i.Order).WithMany(o => o.Items).HasForeignKey(i => i.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
        items.HasOne(i => i.AiPackage).WithMany().HasForeignKey(i => i.AiPackageId)
            .OnDelete(DeleteBehavior.Restrict);
        var rights = modelBuilder.Entity<UserAiEntitlement>();
        rights.HasIndex(e => e.OrderItemId).IsUnique();
        // SQLite cho phép nhiều NULL trong unique index; chặn khoản tặng thứ hai cho cùng user.
        rights.HasIndex(e => e.UserId).IsUnique().HasFilter("[OrderItemId] IS NULL");
        rights.HasIndex(e => new { e.UserId, e.ExpiresAt });
        rights.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        rights.HasOne(e => e.OrderItem).WithOne().HasForeignKey<UserAiEntitlement>(e => e.OrderItemId)
            .OnDelete(DeleteBehavior.Restrict);
        rights.ToTable(t => t.HasCheckConstraint("CK_Entitlements_Credits",
            "[RemainingCredits] >= 0 AND [RemainingCredits] <= [TotalCredits]"));
        var logs = modelBuilder.Entity<AiUsageLog>();
        logs.Property(l => l.RequestKey).HasMaxLength(180);
        logs.HasIndex(l => new { l.UserId, l.RequestKey }).IsUnique();
        logs.HasOne(l => l.User).WithMany().HasForeignKey(l => l.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        logs.HasOne(l => l.Entitlement).WithMany().HasForeignKey(l => l.UserAiEntitlementId)
            .OnDelete(DeleteBehavior.Restrict);

        // Blog Categories
        var blogCategories = modelBuilder.Entity<BlogCategory>();
        blogCategories.HasIndex(x => x.Name).IsUnique();

        // Blog Posts
        var blogs = modelBuilder.Entity<BlogPost>();
        blogs.HasIndex(x => x.Slug).IsUnique();
        blogs.HasOne(x => x.Category).WithMany(x => x.Posts)
        .HasForeignKey(x => x.CategoryId)
        .OnDelete(DeleteBehavior.Restrict);

        // User Account 
        var users = modelBuilder.Entity<AppUser>();
        users.Property(u => u.Email).HasMaxLength(100);
        users.HasIndex(u => u.Email).IsUnique();
        users.Property(u => u.FullName).HasMaxLength(100);
        users.Property(u => u.Role).HasMaxLength(20);
        users.Property(u => u.Phone).HasMaxLength(20);
        users.Property(u => u.Username).HasMaxLength(30);
        users.HasIndex(u => u.Username).IsUnique();
        users.Property(u => u.Bio).HasMaxLength(250);
        users.Property(u => u.AvatarContentType).HasMaxLength(20);
        users.Property(u => u.AvatarTheme).HasMaxLength(10).HasDefaultValue("violet");
        users.Property(u => u.ShowAiUsage).HasDefaultValue(true).HasSentinel(true);
        users.Property(u => u.ShowChatHistory).HasDefaultValue(true).HasSentinel(true);
        users.Property(u => u.ShowOrders).HasDefaultValue(true).HasSentinel(true);
        users.Property(u => u.ShowActivity).HasDefaultValue(true).HasSentinel(true);
    }
}

public sealed class SqliteGifterContext(DbContextOptions<SqliteGifterContext> options) : GifterContext(options);
