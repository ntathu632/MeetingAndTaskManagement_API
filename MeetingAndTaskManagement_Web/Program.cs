using Microsoft.AspNetCore.DataProtection;
using MeetingAndTaskManagement_Web.Logging;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Navigation;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
builder.UseAppSerilog("web");

// Add services to the container.
builder.Services.AddOptions<ApiClientOptions>()
    .Bind(builder.Configuration.GetSection(ApiClientOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

// Khóa bảo vệ dữ liệu (cookie đăng nhập, chống giả mạo form) lưu ra tệp để không mất phiên khi ứng dụng khởi động lại trên máy chủ
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys")));

builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();

// NFR-SEC-02: cookie HttpOnly, Secure, SameSite=Lax
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Error/AccessDenied";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.SlidingExpiration = false;
    });

builder.Services.AddScoped<IAuthCookieService, AuthCookieService>();
builder.Services.AddTransient<ApiTokenHandler>();

builder.Services.AddHttpClient(ApiTokenHandler.RefreshClientName, ConfigureApiClient);
builder.Services.AddHttpClient<ApiClient>(ConfigureApiClient)
    .AddHttpMessageHandler<ApiTokenHandler>();

builder.Services.AddControllersWithViews(options =>
{
    // UC-01: truy cập trang nào khi chưa đăng nhập cũng chuyển về trang đăng nhập; trang công khai ghi [AllowAnonymous]
    options.Filters.Add(new AuthorizeFilter());
    options.Filters.Add<ApiExceptionFilter>();
    options.Filters.Add<CurrentUserFilter>();
});

builder.Services.AddSingleton<PageAvailability>();

var app = builder.Build();

// NFR-LOG-01: đặt đầu pipeline để log ghi đúng mã trạng thái cuối cùng; tệp tĩnh (css, js, ảnh) chỉ ghi ở mức Verbose
app.UseAppRequestLogging();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error/ServerError");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();


// 404 và các mã lỗi khác không có nội dung: hiển thị trang lỗi chung (SCR-29)
app.UseStatusCodePagesWithReExecute("/Error/Index", "?statusCode={0}");

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Khu vực quản trị: /Admin/Departments, /Admin/Users...
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

static void ConfigureApiClient(IServiceProvider services, HttpClient client)
{
    client.BaseAddress = new Uri(services.GetRequiredService<IOptions<ApiClientOptions>>().Value.BaseUrl);
}
