using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace Gifter.Mvc.ViewModels;

public sealed class ProfileViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [StringLength(100, MinimumLength = 2)]
    [Display(Name = "Họ và tên")]
    public string FullName { get; set; } = "";

    [RegularExpression(@"^[a-zA-Z0-9_]{3,30}$",
        ErrorMessage = "Username dài 3–30 ký tự, chỉ gồm chữ, số và dấu gạch dưới.")]
    [Display(Name = "Tên người dùng")]
    public string? Username { get; set; }

    [StringLength(250)]
    [Display(Name = "Giới thiệu")]
    public string? Bio { get; set; }

    [StringLength(20)]
    [RegularExpression(@"^\+?[0-9 .-]{8,20}$", ErrorMessage = "Số điện thoại không hợp lệ.")]
    [Display(Name = "Số điện thoại")]
    public string? Phone { get; set; }

    [Display(Name = "Ảnh đại diện")]
    public IFormFile? Avatar { get; set; }

    [RegularExpression("^(violet|rose|sage)$")]
    public string AvatarTheme { get; set; } = "violet";
    public bool RemoveAvatar { get; set; }
    public bool ShowAiUsage { get; set; } = true;
    public bool ShowChatHistory { get; set; } = true;
    public bool ShowOrders { get; set; } = true;
    public bool ShowActivity { get; set; } = true;
}

public sealed class ProfileDashboardViewModel
{
    public string FullName { get; set; } = "";
    public string? Username { get; set; }
    public string? Bio { get; set; }
    public string Email { get; set; } = "";
    public string? Phone { get; set; }
    public string Role { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public string Initials { get; set; } = "U";
    public string AvatarTheme { get; set; } = "violet";
    public bool HasAvatar { get; set; }
    public bool OpenEditor { get; set; }
    public bool ShowAiUsage { get; set; }
    public bool ShowChatHistory { get; set; }
    public bool ShowOrders { get; set; }
    public bool ShowActivity { get; set; }
    public bool QuotaEnforced { get; set; }
    public int? ChatCount { get; set; }
    public int? OrderCount { get; set; }
    public int? TotalUsedCredits { get; set; }
    public long? RemainingCredits { get; set; }
    public List<ProfileActivityDay> ActivityDays { get; set; } = [];
    public ProfileViewModel Edit { get; set; } = new();
}

public sealed record ProfileActivityDay(DateTime Date, int UsageCount);
