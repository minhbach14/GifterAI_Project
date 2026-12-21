using System.Threading.RateLimiting;
using Gifter.Mvc.Data;
using Gifter.Mvc.Helpers;
using Gifter.Mvc.Models;
using Microsoft.AspNetCore.Authentication;
using Gifter.Mvc.Services;
using Gifter.Mvc.Services.ProductSearch;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Cookies;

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

// Authentication + Cookies
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);

        options.SlidingExpiration = true;

        // Cookies 
        options.Cookie.Name = "Gifter.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;

        // HTTP -> HTTPS 
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

        // Vô hiệu hóa cookie Admin cũ khi mật khẩu bị đổi hoặc role không còn hợp lệ.
        options.Events.OnValidatePrincipal = async context =>
        {
            var principal = context.Principal;
            if (principal?.IsInRole(Roles.Admin) != true) return;

            var id = CurrentUser.GetId(principal);
            var db = context.HttpContext.RequestServices.GetRequiredService<GifterContext>();
            var passwordHash = id.HasValue
                ? await db.Users.AsNoTracking()
                    .Where(u => u.Id == id.Value && u.Role == Roles.Admin)
                    .Select(u => u.PasswordHash)
                    .SingleOrDefaultAsync(context.HttpContext.RequestAborted)
                : null;
            var sessionVersion = principal.FindFirst(CurrentUser.AdminSessionClaim)?.Value;
            if (passwordHash is not null &&
                string.Equals(sessionVersion, CurrentUser.AdminSessionVersion(passwordHash),
                    StringComparison.Ordinal)) return;

            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        };
    });
builder.Services.AddAuthorization();

// Các service dùng chung
builder.Services.AddScoped<GiftStore>();
builder.Services.AddScoped<ChatHistoryService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<AiUsageService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = "Gifter.Cart";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.IdleTimeout = TimeSpan.FromMinutes(30);
});
builder.Services.AddScoped<AiCartService>();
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
    // Policy gift-search
    options.AddPolicy("gift-search", context =>
    {
        var identity = context.RequestServices
            .GetRequiredService<BrowserIdentity>().Read(context);

        return RateLimitPartition.GetFixedWindowLimiter(
            CurrentUser.GetId(context.User) is int uid
                ? CurrentUser.OwnerKey(uid)
                : identity ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous", _ => new()
            {
                PermitLimit = 8,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
    // Policy account-auth
    options.AddPolicy("account-auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new()
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(5),
            QueueLimit = 0
        }));
});

// Chức năng upload ảnh lên blog
builder.Services.AddScoped<BlogImageService>();

var app = builder.Build();

var seedAdmin = configuration.GetValue<bool>("seed-admin");
var resetAdmin = configuration.GetValue<bool>("reset-admin");
if (seedAdmin && resetAdmin)
    throw new InvalidOperationException("Chỉ chọn một lệnh seed-admin hoặc reset-admin.");

if (resetAdmin)
{
    await DbInitializer.ResetAdminPasswordAsync(app.Services, configuration);
    return;
}

if (seedAdmin)
{
    await DbInitializer.InitializeAsync(
        app.Services,
        configuration
    );

    return;
}

// Middleware
app.UseExceptionHandler(error => error.Run(async context =>
{
    await Results.Problem(
        title: "Gifter tạm thời không thể xử lý yêu cầu.",
        statusCode: StatusCodes.Status500InternalServerError).ExecuteAsync(context);
}));

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseSession();

app.UseRateLimiter();
app.UseAuthorization();

// Routing
app.MapControllers();
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}"
);

app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");

await app.RunAsync();
