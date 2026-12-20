using System;

namespace Gifter.Mvc.Models;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Customer = "Customer";
}

public class AppUser
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Phone { get; set; }
    // Hồ sơ cá nhân
    public string? Username { get; set; }
    public string? Bio { get; set; }
    public byte[]? AvatarData { get; set; }
    public string? AvatarContentType { get; set; }
    public string AvatarTheme { get; set; } = "violet";
    public bool ShowAiUsage { get; set; } = true;
    public bool ShowChatHistory { get; set; } = true;
    public bool ShowOrders { get; set; } = true;
    public bool ShowActivity { get; set; } = true;

    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = Roles.Customer;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
