using System.Text.Json;

namespace Gifter.Mvc.Services;

// Session chỉ lưu ID và số lượng, không lưu giá hoặc quyền lợi.
public sealed class AiCartService(IHttpContextAccessor accessor)
{
    private ISession Session => accessor.HttpContext!.Session;
    private static string Key(int userId) => $"gifter-cart-{userId}";
    public Dictionary<int, int> Get(int userId)
    {
        var json = Session.GetString(Key(userId));
        return json is null ? new() : JsonSerializer.Deserialize<Dictionary<int, int>>(json) ?? new();
    }
    public void Set(int userId, int packageId, int quantity)
    {
        var cart = Get(userId);
        if (quantity is < 0 or > 10) throw new ArgumentOutOfRangeException(nameof(quantity));
        if (quantity == 0) cart.Remove(packageId);
        else cart[packageId] = quantity;
        Session.SetString(Key(userId), JsonSerializer.Serialize(cart));
    }
    public void Clear(int userId) => Session.Remove(Key(userId));
}
