using System.Threading.RateLimiting;
using Gifter.Mvc.Data;
using Gifter.Mvc.Services;
using Gifter.Mvc.Services.ProductSearch;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Net;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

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


// Thư mục dữ liệu của ứng dụng
var dataPath = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(dataPath);

// MVC và bảo mật
builder.Services.AddControllersWithViews();
builder.Services.AddAntiforgery(options => options.HeaderName = "X-Gifter-CSRF");
builder.Services.AddDataProtection()
    .SetApplicationName("Gifter.Mvc")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataPath, "keys")));

// SQLite
var sqliteConnection = new SqliteConnectionStringBuilder(
    configuration.GetConnectionString("GifterSqlite"));

sqliteConnection.DataSource = Path.GetFullPath(
    sqliteConnection.DataSource,
    builder.Environment.ContentRootPath);

builder.Services.AddDbContext<SqliteGifterContext>(
    options => options.UseSqlite(sqliteConnection.ToString()));

builder.Services.AddScoped<GifterContext>(
    services => services.GetRequiredService<SqliteGifterContext>());

// Các service dùng chung
builder.Services.AddScoped<GiftStore>();
builder.Services.AddSingleton<BrowserIdentity>();
builder.Services.AddSingleton<SiteAssets>();
builder.Services.AddMemoryCache();

// Tiki: sử dụng HttpClient riêng
builder.Services.AddHttpClient<TikiSearch>(client =>
{
    client.BaseAddress = new Uri("https://tiki.vn/");
    client.Timeout = TimeSpan.FromSeconds(7);
    client.MaxResponseContentBufferSize = 3 * 1024 * 1024;
    client.DefaultRequestHeaders.UserAgent.ParseAdd("Gifter/1.0");
})
.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    AllowAutoRedirect = false,
    UseCookies = false,
    MaxConnectionsPerServer = 4
});

builder.Services.AddTransient<IProductSearchProvider>(
    sp => sp.GetRequiredService<TikiSearch>());

// SearchAPI Client dùng chung cho Lazada và TikTok Shop
builder.Services.AddHttpClient<SearchApiClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(
        Math.Clamp(configuration.GetValue("SearchApi:TimeoutSeconds", 20), 2, 60));
    client.MaxResponseContentBufferSize = 3 * 1024 * 1024;
    client.DefaultRequestHeaders.UserAgent.ParseAdd("Gifter/1.0");
})
.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    AllowAutoRedirect = false,
    UseCookies = false,
    MaxConnectionsPerServer = 4
});

// Đăng ký các provider sử dụng SearchAPI Client
builder.Services.AddTransient<IProductSearchProvider, TikTokSearch>();
builder.Services.AddTransient<IProductSearchProvider, LazadaSearch>();

// Service điều phối tìm kiếm và gợi ý quà tặng
builder.Services.AddScoped<ProductSearchService>();
builder.Services.AddScoped<GiftAdvisor>();
builder.Services.AddScoped<IGiftExploreService, GiftExploreService>();

// Session lưu tạm danh sách yêu thích và giỏ hàng gói AI
builder.Services.AddHttpContextAccessor();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = "Gifter.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.IsEssential = true;
    options.IdleTimeout = TimeSpan.FromHours(2);
});
builder.Services.AddScoped<IWishlistService, SessionWishlistService>();
builder.Services.AddScoped<ICartService, SessionCartService>();

// Gemini AI
builder.Services.AddOptions<GeminiOptions>().BindConfiguration("Gemini");
builder.Services.AddHttpClient<GeminiClient>(client =>
{
    client.BaseAddress = new Uri("https://generativelanguage.googleapis.com/");
    client.Timeout = Timeout.InfiniteTimeSpan;
});

// Giới hạn số yêu cầu gợi ý quà tặng
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("gift-search", context =>
    {
        var identity = context.RequestServices
            .GetRequiredService<BrowserIdentity>().Read(context);

        return RateLimitPartition.GetFixedWindowLimiter(
            identity ?? "anonymous", _ => new()
            {
                PermitLimit = 8,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
});

// Chức năng upload ảnh lên blog
builder.Services.AddScoped<BlogImageService>();

var app = builder.Build();

// Middleware
app.UseExceptionHandler(error => error.Run(async context =>
{
    await Results.Problem(
        title: "Gifter tạm thời không thể xử lý yêu cầu.",
        statusCode: StatusCodes.Status500InternalServerError).ExecuteAsync(context);
}));

app.UseStaticFiles();
app.UseRouting();
app.Use(async (context, next) =>
{
    var area = context.GetRouteValue("area")?.ToString();

    if (string.Equals(
        area, "Admin",
        StringComparison.OrdinalIgnoreCase))
    {
        var ip = context.Connection.RemoteIpAddress;

        if (ip?.IsIPv4MappedToIPv6 == true)
            ip = ip.MapToIPv4();

        if (!app.Environment.IsDevelopment()
            || ip is null
            || !IPAddress.IsLoopback(ip))
        {
            context.Response.StatusCode = 404;
            return;
        }
    }

    await next();
});

app.UseRateLimiter();
app.UseSession();

// Routing
app.MapControllers();
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}"
);


app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");

await app.RunAsync();
