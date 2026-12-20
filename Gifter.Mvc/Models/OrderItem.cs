namespace Gifter.Mvc.Models;

public sealed class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int AiPackageId { get; set; }
    public AiPackage AiPackage { get; set; } = null!;
    public string PackageName { get; set; } = "";
    public int UnitPrice { get; set; }
    public int Quantity { get; set; }
    public int CreditsPerPackage { get; set; }
    public int? DurationDays { get; set; }
    public long LineTotal => (long)UnitPrice * Quantity;
    // Credits của gói là một snapshot, không đọc lại giá/lượt hiện tại khi cấp quyền.
}
