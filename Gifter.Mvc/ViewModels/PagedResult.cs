namespace Gifter.Mvc.ViewModels;

public sealed class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int TotalItems { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 12;

    public int TotalPages => (int)Math.Ceiling(TotalItems / (double)PageSize);
    public bool HasPreviousPage => Page > 1;
    public bool HasNextPage => Page < TotalPages;

    // Cắt trang trên tập kết quả đã nhận; số trang vượt giới hạn được đưa về trang gần nhất.
    public static PagedResult<T> Create(IReadOnlyCollection<T> source, int page, int pageSize)
    {
        var totalPages = Math.Max(1, (int)Math.Ceiling(source.Count / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);
        return new PagedResult<T>
        {
            Items = source.Skip((page - 1) * pageSize).Take(pageSize).ToArray(),
            TotalItems = source.Count,
            Page = page,
            PageSize = pageSize
        };
    }
}
