using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace Gifter.Mvc.ViewModels;

public sealed record CartLine(int PackageId, string Name, int Price, int Credits,
    int Quantity, int? DurationDays, bool IsAvailable)
{
    public long Total => (long)Price * Quantity;
}
public sealed class CheckoutViewModel
{
    [Required]
    public string CheckoutToken { get; set; } = "";
    [Required, StringLength(100)]
    public string CustomerName { get; set; } = "";
    [Required, StringLength(100), EmailAddress]
    public string Email { get; set; } = "";
    [Required]
    public string QuoteFingerprint { get; set; } = "";
    // Chỉ hiển thị, luôn tái tạo từ DB ở server.
    [BindNever, ValidateNever]
    public List<CartLine> Lines { get; set; } = [];
    public long Total => Lines.Sum(l => l.Total);
    // Chỉ để phát hiện thay đổi, không thay thế việc tính tiền trên server.
    public static string Fingerprint(IEnumerable<CartLine> lines)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("|",
            lines.OrderBy(l => l.PackageId).Select(l => $"{l.PackageId}:{l.Price}:{l.Quantity}:{l.Credits}:{l.DurationDays}")))));
}
