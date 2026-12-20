using System.ComponentModel.DataAnnotations;

namespace Gifter.Mvc.Models;

public class AiPackage
{
    public int Id { get; set; } // Primary key

    [MaxLength(100)]
    public string Name { get; set; } = "";

    [MaxLength(500)]
    public string? Description { get; set; }

    public int Price { get; set; }

    public int Credits { get; set; } // Số lượt sử dụng AI được cấp

    public int? DurationDays { get; set; } // null = không hết hạn theo ngày

    public bool IsActive { get; set; } = true;

    // Ghi log
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}