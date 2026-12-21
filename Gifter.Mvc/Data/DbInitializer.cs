using System.ComponentModel.DataAnnotations;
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

    // CLI only: không tạo Admin mới, không đổi role hoặc xóa dữ liệu.
    public static async Task ResetAdminPasswordAsync(
        IServiceProvider services, IConfiguration configuration)
    {
        var email = configuration["AdminSeed:Email"]?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email) || email.Length > 100 ||
            !new EmailAddressAttribute().IsValid(email))
            throw new InvalidOperationException("Cần chỉ định email Admin hợp lệ bằng --AdminSeed:Email.");

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SqliteGifterContext>();
        await db.Database.MigrateAsync();

        var admin = await db.Users.SingleOrDefaultAsync(
            u => u.Email == email && u.Role == Roles.Admin);
        if (admin is null)
            throw new InvalidOperationException("Không tìm thấy tài khoản Admin khớp email.");

        if (Console.IsInputRedirected)
            throw new InvalidOperationException("Hãy chạy lệnh trong terminal tương tác.");

        var password = ReadHiddenPassword("Mật khẩu Admin mới (12-100 ký tự): ");
        if (string.IsNullOrWhiteSpace(password) || password.Length is < 12 or > 100)
            throw new InvalidOperationException("Mật khẩu Admin cần từ 12 đến 100 ký tự.");

        var confirm = ReadHiddenPassword("Nhập lại mật khẩu: ");
        if (!string.Equals(password, confirm, StringComparison.Ordinal))
            throw new InvalidOperationException("Mật khẩu nhập lại không khớp.");

        admin.PasswordHash = new PasswordHasher<AppUser>().HashPassword(admin, password);
        await db.SaveChangesAsync();
        Console.WriteLine("Đã đặt lại mật khẩu Admin. Hãy đăng nhập bằng mật khẩu mới.");
    }

    private static string ReadHiddenPassword(string prompt)
    {
        Console.Write(prompt);
        var buffer = new System.Text.StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return buffer.ToString();
            }
            if (key.Key == ConsoleKey.Backspace)
            {
                if (buffer.Length > 0) buffer.Length--;
                continue;
            }
            if (!char.IsControl(key.KeyChar))
                buffer.Append(key.KeyChar);
        }
    }

}
