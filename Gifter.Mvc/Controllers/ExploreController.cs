
using Gifter.Mvc.Data;
using Gifter.Mvc.Models;
using Gifter.Mvc.Services.ProductSearch;
using Gifter.Mvc.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gifter.Mvc.Controllers;

public sealed class ExploreController(
    GifterContext db,
    ProductSearchService productSearch) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        [FromQuery] GiftIdeaQuery query,
        CancellationToken ct)
    {
        // Giới hạn số trang và số sản phẩm mỗi trang.
        query.Page = Math.Max(1, query.Page);
        query.PageSize = 12;

        // Bắt đầu truy vấn sản phẩm từ SQLite.
        IQueryable<CatalogProduct> products = db.Products
            .AsNoTracking()
            .Include(p => p.Category);

        // Tìm kiếm theo tên, mô tả hoặc từ khóa.
        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim();

            products = products.Where(p =>
                p.Name.Contains(keyword) ||
                p.Description.Contains(keyword) ||
                p.Keywords.Any(k => k.Contains(keyword)));
        }

        // Lọc theo danh mục.
        if (query.CategoryId.HasValue)
        {
            products = products.Where(p =>
                p.CategoryId == query.CategoryId.Value);
        }

        // Lọc theo người nhận.
        if (!string.IsNullOrWhiteSpace(query.Recipient))
        {
            products = products.Where(p =>
                p.Recipients.Contains(query.Recipient));
        }

        // Lọc theo dịp tặng.
        if (!string.IsNullOrWhiteSpace(query.Occasion))
        {
            products = products.Where(p =>
                p.Occasions.Contains(query.Occasion));
        }

        // Lọc theo ngân sách tối thiểu.
        if (query.MinPrice.HasValue)
        {
            products = products.Where(p =>
                p.Price >= query.MinPrice.Value);
        }

        // Lọc theo ngân sách tối đa.
        if (query.MaxPrice.HasValue)
        {
            products = products.Where(p =>
                p.Price <= query.MaxPrice.Value);
        }

        // Sắp xếp sản phẩm.
        products = query.SortBy switch
        {
            "price-asc" => products.OrderBy(p => p.Price),
            "price-desc" => products.OrderByDescending(p => p.Price),
            _ => products.OrderBy(p => p.Name)
        };

        // Đếm tổng số sản phẩm sau khi lọc.
        var totalItems = await products.CountAsync(ct);

        // Lấy dữ liệu của trang hiện tại.
        var items = await products
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        // Lấy danh mục để hiển thị bộ lọc.
        var categories = await db.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .ToListAsync(ct);

        // Đóng gói dữ liệu gửi sang View.
        var model = new GiftExploreViewModel
        {
            Query = query,
            Results = new PagedResult<CatalogProduct>
            {
                Items = items,
                TotalItems = totalItems,
                Page = query.Page,
                PageSize = query.PageSize
            },
            Categories = categories
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(
        string id,
        string? platform,
        CancellationToken ct)
    {
        // Lấy thông tin quà tặng từ SQLite.
        var product = await db.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        if (product is null)
        {
            return NotFound();
        }

        // Chỉ chấp nhận các sàn được hỗ trợ.
        var supportedPlatforms = new[]
        {
            "Tiki",
            "Lazada",
            "TikTok Shop"
        };

        if (!string.IsNullOrWhiteSpace(platform) &&
            !supportedPlatforms.Contains(
                platform,
                StringComparer.OrdinalIgnoreCase))
        {
            platform = null;
        }

        // Tạo từ khóa tìm kiếm từ tên và keywords của món quà.
        var searchQuery = string.Join(
            " ",
            new[] { product.Name }
                .Concat(product.Keywords)
                .Where(value => !string.IsNullOrWhiteSpace(value)));

        // Tìm sản phẩm tương tự trên các marketplace.
        var offers = await productSearch.FindAsync(
            searchQuery,
            new Budget(0, null),
            ct);

        // Lọc theo sàn nếu người dùng đã chọn.
        if (!string.IsNullOrWhiteSpace(platform))
        {
            offers = offers
                .Where(offer => string.Equals(
                    offer.Platform,
                    platform,
                    StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }

        // Đóng gói dữ liệu gửi sang View.
        var model = new GiftIdeaDetailsViewModel
        {
            Product = product,
            Offers = offers,
            SelectedPlatform = platform
        };

        return View(model);
    }
}
