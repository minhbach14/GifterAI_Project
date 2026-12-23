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
    private static string CheckoutKey(int userId) => $"gifter-cart-checkout-{userId}";

    // Liên kết phiên checkout với đúng giỏ hiện tại.
    private sealed record CheckoutState(string Token, string Fingerprint, int? OrderId);

    private CheckoutState? GetCheckout(int userId)
    {
        var json = Session.GetString(CheckoutKey(userId));
        if (string.IsNullOrEmpty(json)) return null;
        try { return JsonSerializer.Deserialize<CheckoutState>(json); }
        catch (JsonException) { return null; }
    }

    private void SaveCheckout(int userId, CheckoutState state) =>
        Session.SetString(CheckoutKey(userId), JsonSerializer.Serialize(state));

    public string GetOrCreateCheckoutToken(int userId, string fingerprint)
    {
        var state = GetCheckout(userId);
        if (state is not null && state.Fingerprint == fingerprint)
            return state.Token;

        state = new CheckoutState(Guid.NewGuid().ToString("N"), fingerprint, null);
        SaveCheckout(userId, state);
        return state.Token;
    }

    public bool IsCurrentCheckout(int userId, string token) =>
        GetCheckout(userId) is CheckoutState state && state.Token == token;

    public int? CheckoutOrderId(int userId) => GetCheckout(userId)?.OrderId;

    public void ResetCheckout(int userId) => Session.Remove(CheckoutKey(userId));

    public void LinkOrder(int userId, string token, int orderId)
    {
        var state = GetCheckout(userId);
        if (state is not null && state.Token == token)
            SaveCheckout(userId, state with { OrderId = orderId });
    }

    // Chỉ xóa giỏ nếu đây vẫn là giỏ đã tạo đơn vừa thanh toán.
    public bool CompleteCheckout(int userId, int orderId)
    {
        if (GetCheckout(userId)?.OrderId != orderId) return false;
        Clear(userId);
        return true;
    }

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
        // Không vô hiệu hóa checkout nếu số lượng không thực sự thay đổi.
        if (items.GetValueOrDefault(packageId) == quantity) return;
        if (quantity == 0) items.Remove(packageId);
        else
        {
            if (!items.ContainsKey(packageId) && items.Count >= MaxDistinctPackages)
                throw new InvalidOperationException("Giỏ hàng đã đạt giới hạn số loại gói.");
            items[packageId] = quantity;
        }
        if (items.Count == 0) Clear(userId);
        else
        {
            Session.SetString(Key(userId), JsonSerializer.Serialize(items));
            // Đã thay đổi giỏ: một đơn cũ không được phép xóa giỏ mới.
            ResetCheckout(userId);
        }
    }

    public void Remove(int userId, int packageId) => Set(userId, packageId, 0);
    public void Clear(int userId)
    {
        Session.Remove(Key(userId));
        ResetCheckout(userId);
    }
}
