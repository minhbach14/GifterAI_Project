namespace Gifter.Mvc.Models;

// Một dòng trong giỏ. Tên, giá và số lượt luôn đọc từ bảng AiPackages, không lấy từ trình duyệt.
public sealed record CartItem(int PackageId, string Name, int UnitPrice, int Credits, int Quantity)
{
    public long LineTotal => (long)UnitPrice * Quantity;
    public long LineCredits => (long)Credits * Quantity;
}
