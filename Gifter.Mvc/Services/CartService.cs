using Gifter.Mvc.Data;
using Gifter.Mvc.Helpers;
using Gifter.Mvc.Models;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Services;

public interface ICartService
{
    int Count { get; }
    Task<IReadOnlyList<CartItem>> GetItemsAsync(CancellationToken ct);
    Task<string?> AddAsync(int packageId, CancellationToken ct);
    void SetQuantity(int packageId, int quantity);
    void Clear();
}

// Session chỉ giữ mã gói và số lượng; tên, giá và số lượt đọc lại từ SQLite mỗi lần hiển thị.
public sealed class SessionCartService(IHttpContextAccessor accessor, GifterContext db) : ICartService
{
    public const int MaxQuantity = 20;
    private const string Key = "cart";

    private ISession Session => accessor.HttpContext!.Session;

    public int Count => Read().Values.Sum();

    public async Task<IReadOnlyList<CartItem>> GetItemsAsync(CancellationToken ct)
    {
        var quantities = Read();
        if (quantities.Count == 0)
            return [];

        var ids = quantities.Keys.ToArray();
        var packages = await ForSale.Where(package => ids.Contains(package.Id))
            .OrderBy(package => package.Price).ThenBy(package => package.Id)
            .ToListAsync(ct);

        // Gói đã bị xóa hoặc ngừng bán sẽ tự rời khỏi giỏ.
        if (packages.Count != quantities.Count)
        {
            quantities = packages.ToDictionary(package => package.Id, package => quantities[package.Id]);
            Write(quantities);
        }

        return packages.Select(package => new CartItem(
            package.Id, package.Name, package.Price, package.Credits, quantities[package.Id])).ToArray();
    }

    // Trả về tên gói đã thêm, hoặc null nếu gói không còn bán.
    public async Task<string?> AddAsync(int packageId, CancellationToken ct)
    {
        var name = await ForSale.Where(package => package.Id == packageId)
            .Select(package => package.Name).FirstOrDefaultAsync(ct);
        if (name is null)
            return null;

        var quantities = Read();
        quantities[packageId] = Math.Min(quantities.GetValueOrDefault(packageId) + 1, MaxQuantity);
        Write(quantities);
        return name;
    }

    public void SetQuantity(int packageId, int quantity)
    {
        var quantities = Read();
        if (!quantities.ContainsKey(packageId))
            return;

        if (quantity <= 0)
            quantities.Remove(packageId);
        else
            quantities[packageId] = Math.Min(quantity, MaxQuantity);
        Write(quantities);
    }

    public void Clear() => Session.Remove(Key);

    // Gói miễn phí là bản trải nghiệm, không cần mua qua giỏ.
    private IQueryable<AiPackage> ForSale =>
        db.AiPackages.AsNoTracking().Where(package => package.IsActive && package.Price > 0);

    private Dictionary<int, int> Read() => Session.GetJson<Dictionary<int, int>>(Key) ?? [];
    private void Write(Dictionary<int, int> quantities) => Session.SetJson(Key, quantities);
}
