using System.Text.Json;

namespace Gifter.Mvc.Services;

// Mỗi khách hàng có một giỏ riêng trong Session của trình duyệt.
// Chỉ lưu ID gói và số lượng, không lưu giá hoặc quyền lợi.
public sealed class AiCartService(IHttpContextAccessor accessor)
{
    public const int MaxQuantity = 10;
    public const int MaxDistinctPackages = 20;

    private ISession Session => accessor.HttpContext!.Session;
    private static string Key(int userId) => $"gifter-cart-{userId}";

    public Dictionary<int, int> Get(int userId)
    {
        var json = Session.GetString(Key(userId));
        if (string.IsNullOrEmpty(json)) return new();
        try
        {
            return (JsonSerializer.Deserialize<Dictionary<int, int>>(json) ?? new())
                .Where(x => x.Key > 0 && x.Value is >= 1 and <= MaxQuantity)
                .Take(MaxDistinctPackages)
                .ToDictionary(x => x.Key, x => x.Value);
        }
        catch (JsonException)
        {
            // Session cũ/hỏng không được làm cả trang web lỗi.
            return new();
        }
    }

    public int Count(int userId) => Get(userId).Values.Sum();

    public void Set(int userId, int packageId, int quantity)
    {
        if (packageId <= 0) throw new ArgumentOutOfRangeException(nameof(packageId));
        if (quantity is < 0 or > MaxQuantity)
            throw new ArgumentOutOfRangeException(nameof(quantity));

        var items = Get(userId);
        if (quantity == 0) items.Remove(packageId);
        else
        {
            if (!items.ContainsKey(packageId) && items.Count >= MaxDistinctPackages)
                throw new InvalidOperationException("Giỏ hàng đã đạt giới hạn số loại gói.");
            items[packageId] = quantity;
        }
        if (items.Count == 0) Clear(userId);
        else Session.SetString(Key(userId), JsonSerializer.Serialize(items));
    }

    public void Remove(int userId, int packageId) => Set(userId, packageId, 0);
    public void Clear(int userId) => Session.Remove(Key(userId));
}
