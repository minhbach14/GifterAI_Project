using System.ComponentModel.DataAnnotations;

namespace Gifter.Mvc.Models;

public class BlogPost
{
    public int Id { get; set; }

    [MaxLength(200)]
    public string Title { get; set; } = "";

    [MaxLength(200)]
    public string Slug { get; set; } = "";

    [MaxLength(300)]
    public string? Summary { get; set; }

    [MaxLength(20000)]
    public string Content { get; set; } = "";

    public string? CoverImageUrl { get; set; }

    public bool IsPublished { get; set; }

    // Ghi log
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public DateTime? PublishedAt { get; set; }

    // Foreign Key
    public int CategoryId { get; set; }

    // Navigation Property
    public BlogCategory? Category { get; set; }
}