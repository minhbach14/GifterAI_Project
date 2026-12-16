using System.ComponentModel.DataAnnotations;

namespace Gifter.Mvc.ViewModels;

// Điều kiện tìm kiếm trên trang Khám phá, đọc từ query string.
public sealed class GiftIdeaQuery : IValidatableObject
{
    [StringLength(80, ErrorMessage = "Từ khóa tối đa 80 ký tự.")]
    public string? Keyword { get; set; }

    public string? Category { get; set; }
    public string? Recipient { get; set; }
    public string? Occasion { get; set; }
    public string? Platform { get; set; }

    [Range(0, 1_000_000_000, ErrorMessage = "Giá tối thiểu chưa hợp lệ.")]
    public int? MinPrice { get; set; }

    [Range(0, 1_000_000_000, ErrorMessage = "Giá tối đa chưa hợp lệ.")]
    public int? MaxPrice { get; set; }

    public string? SortBy { get; set; }
    public int Page { get; set; } = 1;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (MinPrice > MaxPrice)
            yield return new ValidationResult("Giá tối thiểu phải nhỏ hơn hoặc bằng giá tối đa.", [nameof(MinPrice)]);
    }

    // Giữ nguyên bộ lọc khi chuyển trang hoặc đổi sàn.
    public Dictionary<string, string> ToRouteValues(int page, string? platform)
    {
        var values = new Dictionary<string, string?>
        {
            [nameof(Keyword)] = Keyword,
            [nameof(Category)] = Category,
            [nameof(Recipient)] = Recipient,
            [nameof(Occasion)] = Occasion,
            [nameof(Platform)] = platform,
            [nameof(MinPrice)] = MinPrice?.ToString(),
            [nameof(MaxPrice)] = MaxPrice?.ToString(),
            [nameof(SortBy)] = SortBy,
            [nameof(Page)] = page > 1 ? page.ToString() : null
        };
        return values.Where(entry => !string.IsNullOrEmpty(entry.Value))
            .ToDictionary(entry => entry.Key, entry => entry.Value!);
    }
}
