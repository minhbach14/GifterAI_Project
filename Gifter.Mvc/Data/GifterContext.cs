using Gifter.Mvc.Models;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Data;

public abstract class GifterContext(DbContextOptions options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<CatalogProduct> Products => Set<CatalogProduct>();
    public DbSet<GiftReply> GiftReplies => Set<GiftReply>();
    public DbSet<AiPackage> AiPackages => Set<AiPackage>();
    public DbSet<BlogCategory> BlogCategories => Set<BlogCategory>();
    public DbSet<BlogPost> BlogPosts => Set<BlogPost>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var categories = modelBuilder.Entity<Category>();
        categories.Property(c => c.Name).HasMaxLength(100);
        categories.HasIndex(c => c.Name).IsUnique();
        categories.HasData(CatalogSeed.Categories);

        var products = modelBuilder.Entity<CatalogProduct>();
        products.Property(p => p.Id).HasMaxLength(80).IsUnicode(false);
        products.Property(p => p.Name).HasMaxLength(200);
        products.Property(p => p.Currency).HasMaxLength(3).IsUnicode(false);
        products.Property(p => p.Description).HasMaxLength(1000);
        products.Property(p => p.Merchant).HasMaxLength(100);
        products.Property(p => p.PurchaseUrl).HasMaxLength(2048);
        products.Property(p => p.LinkType).HasMaxLength(16).IsUnicode(false);
        products.HasOne(p => p.Category).WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
        products.ToTable(table => table.HasCheckConstraint("CK_Products_Price", "[Price] >= 0"));
        products.HasData(CatalogSeed.Products);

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

        var blogCategories = modelBuilder.Entity<BlogCategory>();
        blogCategories.HasIndex(x => x.Name).IsUnique();

        var blogs = modelBuilder.Entity<BlogPost>();
        blogs.HasIndex(x => x.Slug).IsUnique();

        blogs.HasOne(x => x.Category).WithMany(x => x.Posts)
        .HasForeignKey(x => x.CategoryId)
        .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SqliteGifterContext(DbContextOptions<SqliteGifterContext> options) : GifterContext(options);
