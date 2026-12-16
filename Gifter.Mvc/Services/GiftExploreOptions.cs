namespace Gifter.Mvc.Services;

// SearchTerm là cụm từ được ghép vào từ khóa gửi tới các sàn.
public sealed record GiftExploreOption(string Value, string Label, string SearchTerm);

public static class GiftExploreOptions
{
    public static readonly IReadOnlyList<GiftExploreOption> Categories =
    [
        new("home", "Nhà cửa & trang trí", "trang trí nhà"),
        new("drinkware", "Bình, ly & trà cụ", "bình ly"),
        new("beauty", "Làm đẹp & chăm sóc", "chăm sóc da"),
        new("jewelry", "Trang sức & phụ kiện", "trang sức"),
        new("tech", "Đồ công nghệ", "phụ kiện công nghệ"),
        new("books", "Sách & sổ tay", "sổ tay"),
        new("food", "Bánh kẹo & đặc sản", "hộp quà bánh kẹo"),
        new("flowers", "Hoa & gấu bông", "hoa gấu bông")
    ];

    public static readonly IReadOnlyList<GiftExploreOption> Recipients =
    [
        new("girlfriend", "Bạn gái", "bạn gái"),
        new("boyfriend", "Bạn trai", "bạn trai"),
        new("parents", "Bố mẹ", "bố mẹ"),
        new("friend", "Bạn bè", "bạn bè"),
        new("colleague", "Đồng nghiệp", "đồng nghiệp")
    ];

    public static readonly IReadOnlyList<GiftExploreOption> Occasions =
    [
        new("birthday", "Sinh nhật", "sinh nhật"),
        new("valentine", "Valentine", "valentine"),
        new("christmas", "Giáng sinh", "giáng sinh"),
        new("anniversary", "Kỷ niệm", "kỷ niệm")
    ];

    public static readonly IReadOnlyList<GiftExploreOption> Sorts =
    [
        new("relevance", "Phù hợp nhất", ""),
        new("price-asc", "Giá thấp đến cao", ""),
        new("price-desc", "Giá cao đến thấp", ""),
        new("popular", "Bán chạy nhất", ""),
        new("rating", "Đánh giá cao nhất", "")
    ];

    public static string? TermFor(IReadOnlyList<GiftExploreOption> options, string? value) =>
        options.FirstOrDefault(option => option.Value == value)?.SearchTerm;
}
