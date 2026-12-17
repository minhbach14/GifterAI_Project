using System.ComponentModel.DataAnnotations;
using Gifter.Mvc.Migrations.Sqlite;
using Gifter.Mvc.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Data;

public class DbInitializer
{
    public static async Task InitializeAsync(
        IServiceProvider services,
        IConfiguration configuration)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SqliteGifterContext>();

        await db.Database.MigrateAsync();
        if (await db.Users.AnyAsync(u => u.Role == Roles.Admin))
        {
            Console.WriteLine("Tài khoản Admin đã tồn tại.");
            return;
        }

        var email = configuration["AdminSeed:Email"]?.Trim().ToLowerInvariant();
        var password = configuration["AdminSeed:Password"];
        if (string.IsNullOrWhiteSpace(email)
            || email.Length > 100
            || !new EmailAddressAttribute().IsValid(email)
            || string.IsNullOrWhiteSpace(password)
            || password.Length is < 12 or > 100
        )
        {
            throw new InvalidOperationException("Thiếu email hoặc mật khẩu Admin hợp lệ (12-100 ký tự).");
        }

        if (await db.Users.AnyAsync(u => u.Email == email))
        {
            throw new InvalidOperationException("Email đã thuộc tài khoản khác.");
        }

        // Khởi tạo Admin 
        var admin = new AppUser
        {
            Email = email,
            FullName = "Administrator",
            Role = Roles.Admin
        };

        // Hash mật khẩu 
        admin.PasswordHash = new PasswordHasher<AppUser>().HashPassword(admin, password);
        db.Users.Add(admin);
        await db.SaveChangesAsync();
        Console.WriteLine("Đã khởi tạo Admin.");
    }
}
