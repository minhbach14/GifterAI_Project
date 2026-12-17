using Gifter.Mvc.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic;

namespace Gifter.Mvc.Data;

public abstract class GifterContext(DbContextOptions options) : DbContext(options)
{
    public DbSet<GiftReply> GiftReplies => Set<GiftReply>();
    public DbSet<AiPackage> AiPackages => Set<AiPackage>();
    public DbSet<BlogCategory> BlogCategories => Set<BlogCategory>();
    public DbSet<BlogPost> BlogPosts => Set<BlogPost>();
    public DbSet<AppUser> Users => Set<AppUser>();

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
    }
}

public sealed class SqliteGifterContext(DbContextOptions<SqliteGifterContext> options) : GifterContext(options);
