using System.Threading.RateLimiting;
using Gifter.Mvc.Data;
using Gifter.Mvc.Helpers;
using Gifter.Mvc.Services;
using Gifter.Mvc.Services.ProductSearch;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

// =====================================================
// 1. KIỂM TRA CẤU HÌNH MÔI TRƯỜNG DEVELOPMENT
// =====================================================

if (builder.Environment.IsDevelopment())
{
    const string keyName = "SearchApi:ApiKey";

    Console.WriteLine(
        $"Environment: {builder.Environment.EnvironmentName}");

    foreach (var provider in
        ((IConfigurationRoot)configuration).Providers.Reverse())
    {
        if (provider.TryGet(keyName, out var value))
        {
            Console.WriteLine(
                $"[SearchAPI Config] Source: {provider}");

            Console.WriteLine(
                $"[SearchAPI Config] Key length: {value?.Trim().Length ?? 0}");
        }
    }
}

// =====================================================
// 2. THƯ MỤC DỮ LIỆU ỨNG DỤNG
// =====================================================

var dataPath = Path.Combine(
    builder.Environment.ContentRootPath,
    "App_Data");

Directory.CreateDirectory(dataPath);

// =====================================================
// 3. MVC VÀ BẢO MẬT
// =====================================================

builder.Services.AddControllersWithViews();

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-Gifter-CSRF";
});

builder.Services.AddDataProtection()
    .SetApplicationName("Gifter.Mvc")
    .PersistKeysToFileSystem(
        new DirectoryInfo(Path.Combine(dataPath, "keys")));

// =====================================================
// 4. DATABASE - SQLITE & ENTITY FRAMEWORK CORE
// =====================================================

var sqliteConnection = new SqliteConnectionStringBuilder(
    configuration.GetConnectionString("GifterSqlite"));

sqliteConnection.DataSource = Path.GetFullPath(
    sqliteConnection.DataSource,
    builder.Environment.ContentRootPath);

builder.Services.AddDbContext<SqliteGifterContext>(
    options => options.UseSqlite(sqliteConnection.ToString()));

builder.Services.AddScoped<GifterContext>(
    services => services.GetRequiredService<SqliteGifterContext>());

// =====================================================
// 5. AUTHENTICATION & AUTHORIZATION
// =====================================================

builder.Services
    .AddAuthentication(
        CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";

        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;

        options.Cookie.Name = "Gifter.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;

        options.Cookie.SecurePolicy =
            builder.Environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;
    });

builder.Services.AddAuthorization();

// =====================================================
// 6. SESSION & CACHE
// =====================================================

builder.Services.AddHttpContextAccessor();

builder.Services.AddDistributedMemoryCache();

builder.Services.AddMemoryCache();

builder.Services.AddSession(options =>
{
    options.Cookie.Name = "Gifter.Cart";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;

    options.IdleTimeout = TimeSpan.FromMinutes(30);

    options.Cookie.SecurePolicy =
        builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
});

// =====================================================
// 7. SERVICE DÙNG CHUNG
// =====================================================

builder.Services.AddScoped<GiftStore>();

builder.Services.AddSingleton<BrowserIdentity>();

builder.Services.AddSingleton<SiteAssets>();

// =====================================================
// 8. QUẢN LÝ TÀI KHOẢN, LỊCH SỬ CHAT VÀ AI CREDITS
// =====================================================

builder.Services.AddScoped<ChatHistoryService>();

builder.Services.AddScoped<AiUsageService>();

// =====================================================
// 9. GIỎ HÀNG & DANH SÁCH YÊU THÍCH
// =====================================================

// Quản lý giỏ hàng chứa các gói AI
builder.Services.AddScoped<AiCartService>();

// Quản lý danh sách sản phẩm yêu thích
builder.Services.AddScoped<WishlistService>();

// =====================================================
// 10. QUẢN LÝ ĐƠN HÀNG & THANH TOÁN VNPAY
// =====================================================

// Xử lý nghiệp vụ đơn hàng
builder.Services.AddScoped<OrderService>();

// Xử lý thanh toán và đối soát VNPAY
builder.Services.AddScoped<VnPayPaymentService>();

// HttpClient dành riêng cho VNPAY Sandbox
builder.Services.AddHttpClient("VnPaySandbox", client =>
{
    client.Timeout = TimeSpan.FromSeconds(20);
})
.ConfigurePrimaryHttpMessageHandler(() =>
    new HttpClientHandler
    {
        AllowAutoRedirect = false
    });

// =====================================================
// 11. TÌM KIẾM SẢN PHẨM - TIKI
// =====================================================

builder.Services.AddHttpClient<TikiSearch>(client =>
{
    client.BaseAddress = new Uri("https://tiki.vn/");
    client.Timeout = TimeSpan.FromSeconds(7);

    client.MaxResponseContentBufferSize =
        3 * 1024 * 1024;

    client.DefaultRequestHeaders.UserAgent
        .ParseAdd("Gifter/1.0");
})
.ConfigurePrimaryHttpMessageHandler(() =>
    new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        MaxConnectionsPerServer = 4
    });

builder.Services.AddTransient<IProductSearchProvider>(
    sp => sp.GetRequiredService<TikiSearch>());

// =====================================================
// 12. SEARCHAPI - LAZADA & TIKTOK SHOP
// =====================================================

builder.Services.AddHttpClient<SearchApiClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(
        Math.Clamp(
            configuration.GetValue(
                "SearchApi:TimeoutSeconds", 20),
            2,
            60));

    client.MaxResponseContentBufferSize =
        3 * 1024 * 1024;

    client.DefaultRequestHeaders.UserAgent
        .ParseAdd("Gifter/1.0");
})
.ConfigurePrimaryHttpMessageHandler(() =>
    new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        MaxConnectionsPerServer = 4
    });

builder.Services.AddTransient<
    IProductSearchProvider, TikTokSearch>();

builder.Services.AddTransient<
    IProductSearchProvider, LazadaSearch>();

// =====================================================
// 13. GIFT ADVISOR & GIFT EXPLORE
// =====================================================

builder.Services.AddScoped<ProductSearchService>();

builder.Services.AddScoped<GiftAdvisor>();

builder.Services.AddScoped<
    IGiftExploreService, GiftExploreService>();

// =====================================================
// 14. GEMINI AI
// =====================================================

builder.Services.AddOptions<GeminiOptions>()
    .BindConfiguration("Gemini");

builder.Services.AddHttpClient<GeminiClient>(client =>
{
    client.BaseAddress = new Uri(
        "https://generativelanguage.googleapis.com/");

    client.Timeout = Timeout.InfiniteTimeSpan;
});

// =====================================================
// 15. RATE LIMITING
// =====================================================

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode =
        StatusCodes.Status429TooManyRequests;

    // Giới hạn yêu cầu tìm kiếm và gợi ý quà tặng
    options.AddPolicy("gift-search", context =>
    {
        var identity = context.RequestServices
            .GetRequiredService<BrowserIdentity>()
            .Read(context);

        return RateLimitPartition.GetFixedWindowLimiter(
            CurrentUser.GetId(context.User) is int uid
                ? CurrentUser.OwnerKey(uid)
                : identity
                    ?? context.Connection.RemoteIpAddress?.ToString()
                    ?? "anonymous",
            _ => new()
            {
                PermitLimit = 8,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });

    // Giới hạn yêu cầu xác thực tài khoản
    options.AddPolicy("account-auth", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            _ => new()
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(5),
                QueueLimit = 0
            }));
});

// =====================================================
// 16. QUẢN LÝ BLOG
// =====================================================

builder.Services.AddScoped<BlogImageService>();

// =====================================================
// 17. BUILD APPLICATION
// =====================================================

var app = builder.Build();

// =====================================================
// 18. KHỞI TẠO TÀI KHOẢN ADMIN
// =====================================================

if (configuration.GetValue<bool>("seed-admin"))
{
    await DbInitializer.InitializeAsync(
        app.Services,
        configuration);

    return;
}

// =====================================================
// 19. EXCEPTION HANDLING
// =====================================================

app.UseExceptionHandler(error =>
    error.Run(async context =>
    {
        await Results.Problem(
            title: "Gifter tạm thời không thể xử lý yêu cầu.",
            statusCode: StatusCodes.Status500InternalServerError
        ).ExecuteAsync(context);
    }));

// =====================================================
// 20. MIDDLEWARE PIPELINE
// =====================================================

// Phục vụ CSS, JavaScript, hình ảnh
app.UseStaticFiles();

// Xác định tuyến đường của request
app.UseRouting();

// Xác thực tài khoản
app.UseAuthentication();

// Khởi tạo và truy cập Session
app.UseSession();

// Giới hạn số lượng request
app.UseRateLimiter();

// Kiểm tra quyền truy cập
app.UseAuthorization();

// =====================================================
// 21. ROUTING
// =====================================================

// Attribute Routing
app.MapControllers();

// Routing dành cho Admin Area
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}"
);

// Routing dành cho website khách hàng
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);

// =====================================================
// 22. RUN APPLICATION
// =====================================================

await app.RunAsync();
