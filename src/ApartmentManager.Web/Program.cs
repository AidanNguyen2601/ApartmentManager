using System.Security.Claims;
using System.Text.Json.Serialization;
using ApartmentManager.Infrastructure;
using ApartmentManager.Infrastructure.Persistence;
using ApartmentManager.Modules.Core.Application;
using ApartmentManager.SharedKernel;
using ApartmentManager.Web.Api;
using ApartmentManager.Web.Components;
using ApartmentManager.Web.Components.Shared;
using ApartmentManager.Web.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using MudBlazor;
using MudBlazor.Services;

// Định dạng ngày, số theo tiếng Việt (thứ trong tuần, dấu phân cách hàng nghìn)
var vi = new System.Globalization.CultureInfo("vi-VN");
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = vi;
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = vi;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;
// Cho phép chạy như Windows Service (không ảnh hưởng khi chạy bình thường / Docker)
builder.Host.UseWindowsService(o => o.ServiceName = "ApartmentManager");

// ---------- Hạ tầng + phân hệ ----------
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<ICurrentUser>(sp => sp.GetRequiredService<CurrentUser>());
builder.Services.AddScoped<CircuitHandler, UserCircuitHandler>();
builder.Services.AddApartmentManager(config, runJobs: config.GetValue("Jobs:Enabled", true));
builder.Services.AddMemoryCache();
builder.Services.AddScoped<CookieValidator>();
// Thông báo đẩy về điện thoại cư dân (Firebase). Chưa có file khoá Push:Fcm → tự tắt.
builder.Services.Configure<ApartmentManager.Web.Push.FcmOptions>(o =>
{
    config.GetSection("Push:Fcm").Bind(o);
    // đường dẫn tương đối tính từ thư mục ứng dụng (Windows Service chạy với thư mục hiện tại là System32)
    if (!string.IsNullOrWhiteSpace(o.CredentialsFile) && !Path.IsPathRooted(o.CredentialsFile))
        o.CredentialsFile = Path.Combine(builder.Environment.ContentRootPath, o.CredentialsFile);
});
builder.Services.AddHttpClient(ApartmentManager.Web.Push.FcmPushSender.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddSingleton<IPushSender, ApartmentManager.Web.Push.FcmPushSender>();

// Khoá ký cookie đăng nhập: lưu ra thư mục cố định (Docker gắn volume riêng) để
// tạo lại container / khởi động lại không làm mọi người bị đăng xuất.
var keysPath = config["DataProtection:KeysPath"];
if (string.IsNullOrWhiteSpace(keysPath)) keysPath = "data/keys";
if (!Path.IsPathRooted(keysPath)) keysPath = Path.Combine(builder.Environment.ContentRootPath, keysPath);
Directory.CreateDirectory(keysPath);
builder.Services.AddDataProtection()
    .SetApplicationName("ApartmentManager")
    .PersistKeysToFileSystem(new DirectoryInfo(keysPath));

// ---------- Xác thực: cookie cho web, JWT cho app mobile ----------
var jwt = config.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 32)
{
    if (!builder.Environment.IsDevelopment()) throw new InvalidOperationException("Cấu hình Jwt:Key (≥ 32 ký tự) trước khi chạy môi trường thật.");
    jwt.Key = "dev-only-key-change-me-0123456789abcdef";
}
builder.Services.Configure<JwtOptions>(o => { o.Issuer = jwt.Issuer; o.Audience = jwt.Audience; o.Key = jwt.Key; o.AccessTokenHours = jwt.AccessTokenHours; });
builder.Services.AddSingleton<JwtTokenService>();

builder.Services.AddAuthentication(o =>
    {
        o.DefaultScheme = "smart";
        o.DefaultChallengeScheme = "smart";
    })
    .AddPolicyScheme("smart", "Cookie hoặc JWT", o => o.ForwardDefaultSelector = ctx =>
        ctx.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) || IsTokenDownload(ctx.Request)
            ? JwtBearerDefaults.AuthenticationScheme : CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/login";
        o.AccessDeniedPath = "/access-denied";
        o.Cookie.Name = "qlcc.auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromHours(10);
        o.SlidingExpiration = true;
        o.Events.OnValidatePrincipal = ctx => ctx.HttpContext.RequestServices.GetRequiredService<CookieValidator>().ValidateAsync(ctx);
        // API gọi bằng cookie: trả 401/403 thay vì chuyển hướng trang đăng nhập
        o.Events.OnRedirectToLogin = ctx => { if (ctx.Request.Path.StartsWithSegments("/api")) ctx.Response.StatusCode = 401; else ctx.Response.Redirect(ctx.RedirectUri); return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = ctx => { if (ctx.Request.Path.StartsWithSegments("/api")) ctx.Response.StatusCode = 403; else ctx.Response.Redirect(ctx.RedirectUri); return Task.CompletedTask; };
    })
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = JwtTokenService.Validation(jwt);
        o.Events = new JwtBearerEvents
        {
            // App mobile mở file bằng trình duyệt/ứng dụng ngoài: cho phép token trên query, CHỈ với đường dẫn tải file
            OnMessageReceived = ctx =>
            {
                if (IsTokenDownload(ctx.Request)) ctx.Token = ctx.Request.Query["access_token"];
                return Task.CompletedTask;
            },
            OnTokenValidated = async ctx =>
            {
                // tài khoản bị khoá / đổi mật khẩu: token cũ hết hiệu lực
                var uid = ctx.Principal?.FindFirst(ClaimNames.UserId)?.Value;
                var stamp = ctx.Principal?.FindFirst(ClaimNames.Stamp)?.Value;
                var session = Guid.TryParse(uid, out var g) ? await ctx.HttpContext.RequestServices.GetRequiredService<AuthService>().GetSessionAsync(g) : null;
                if (session is null || session.SecurityStamp.ToString() != stamp) ctx.Fail("Phiên đăng nhập đã hết hiệu lực.");
            }
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();

// ---------- Blazor + MudBlazor ----------
builder.Services.AddRazorComponents().AddInteractiveServerComponents(o => o.DetailedErrors = builder.Environment.IsDevelopment());
builder.Services.AddMudServices(c =>
{
    c.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomRight;
    c.SnackbarConfiguration.VisibleStateDuration = 4000;
});
builder.Services.AddScoped<UiState>();
builder.Services.AddScoped<ApartmentManager.Web.Components.Layout.UserUi>();

// ---------- API ----------
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
});
builder.Services.AddCors(o => o.AddPolicy("mobile", p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

// ---------- Khởi tạo database ----------
using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<DataSeeder>().RunAsync();

app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
    app.UseHsts();
}
// Ngôn ngữ giao diện theo cookie (người dùng chọn trong Tuỳ chỉnh giao diện); mặc định tiếng Việt
var localization = new RequestLocalizationOptions()
    .SetDefaultCulture(ApartmentManager.Web.Localization.L10n.Vietnamese)
    .AddSupportedCultures(ApartmentManager.Web.Localization.L10n.Supported)
    .AddSupportedUICultures(ApartmentManager.Web.Localization.L10n.Supported);
// Chỉ theo lựa chọn của người dùng (cookie), không theo ngôn ngữ trình duyệt: máy Windows tiếng Anh vẫn mặc định tiếng Việt
// Riêng API /api (app cư dân): theo header Accept-Language app gửi lên ("en" → tiếng Anh), không có thì tiếng Việt
localization.RequestCultureProviders =
[
    new Microsoft.AspNetCore.Localization.CustomRequestCultureProvider(ctx => Task.FromResult(
        ctx.Request.Path.StartsWithSegments("/api")
            ? new Microsoft.AspNetCore.Localization.ProviderCultureResult(
                ctx.Request.Headers.AcceptLanguage.ToString().StartsWith("en", StringComparison.OrdinalIgnoreCase)
                    ? ApartmentManager.Web.Localization.L10n.English : ApartmentManager.Web.Localization.L10n.Vietnamese)
            : null)),
    new Microsoft.AspNetCore.Localization.CookieRequestCultureProvider(),
];
app.UseRequestLocalization(localization);
app.UseMiddleware<ApiExceptionMiddleware>();
app.UseCors("mobile");
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapOpenApi("/api/openapi/{documentName}.json");
app.MapAccountEndpoints();
app.MapApi();
app.MapGet("/health", () => Results.Ok(new { status = "ok", time = DateTime.UtcNow }));
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();

public partial class Program
{
    private static bool IsTokenDownload(HttpRequest r) =>
        HttpMethods.IsGet(r.Method) && r.Query.ContainsKey("access_token") &&
        r.Path.StartsWithSegments("/files");
}
