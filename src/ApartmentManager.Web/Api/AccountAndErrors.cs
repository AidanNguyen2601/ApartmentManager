using System.Security.Claims;
using ApartmentManager.Modules.Core.Application;
using ApartmentManager.SharedKernel;
using ApartmentManager.Web.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

namespace ApartmentManager.Web.Api;

/// <summary>Đổi lỗi nghiệp vụ thành JSON {message} cho API (400/403/404).</summary>
public sealed class ApiExceptionMiddleware(RequestDelegate next, ILogger<ApiExceptionMiddleware> log)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        try { await next(ctx); }
        catch (AppException ex) when (ctx.Request.Path.StartsWithSegments("/api") || ctx.Request.Path.StartsWithSegments("/files"))
        {
            ctx.Response.StatusCode = ex switch { NotFoundException => 404, ForbiddenException => 403, _ => 400 };
            // Dịch theo ngôn ngữ của yêu cầu (app cư dân gửi Accept-Language; web theo cookie)
            var errors = (ex as ValidationException)?.Errors.ToDictionary(e => e.Key, e => e.Value.Select(T).ToArray());
            await ctx.Response.WriteAsJsonAsync(new { message = T(ex.Message), errors });
        }
        catch (Exception ex) when (ctx.Request.Path.StartsWithSegments("/api") && !ctx.Response.HasStarted)
        {
            log.LogError(ex, "Lỗi API {Path}", ctx.Request.Path);
            ctx.Response.StatusCode = 500;
            await ctx.Response.WriteAsJsonAsync(new { message = T("Lỗi hệ thống, vui lòng thử lại sau.") });
        }
    }
}

public static class AccountEndpoints
{
    public static void MapAccountEndpoints(this WebApplication app)
    {
        // Form đăng nhập (trang /login render tĩnh, POST về đây)
        app.MapPost("/account/login", async ([FromForm] string userName, [FromForm] string password, [FromForm] string? returnUrl,
            AuthService auth, PreferenceService prefs, HttpContext http) =>
        {
            var back = string.IsNullOrEmpty(returnUrl) || !returnUrl.StartsWith('/') || returnUrl.StartsWith("//") ? "/" : returnUrl;
            try
            {
                var u = await auth.LoginAsync(userName, password, Modules.Core.Domain.UserKind.Staff);
                var identity = new ClaimsIdentity(Principals.ClaimsOf(u), CookieAuthenticationDefaults.AuthenticationScheme, ClaimTypes.Name, ClaimTypes.Role);
                await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
                // Người dùng vừa chọn ngôn ngữ trên trình duyệt này (có cookie) → lựa chọn đó thắng và được lưu cho tài khoản.
                // Không có cookie (máy mới) → giữ ngôn ngữ đã lưu; giao diện tự đồng bộ sau khi vào.
                if (http.Request.Cookies.ContainsKey(Microsoft.AspNetCore.Localization.CookieRequestCultureProvider.DefaultCookieName))
                {
                    try
                    {
                        var ui = await prefs.GetForAsync<Components.Layout.UiSettings>(u.Id, Components.Layout.UserUi.Key) ?? new();
                        if (ui.Language != Localization.L10n.Lang) { ui.Language = Localization.L10n.Lang; await prefs.SaveForAsync(u.Id, Components.Layout.UserUi.Key, ui); }
                    }
                    catch { /* không chặn đăng nhập */ }
                }
                return Results.Redirect(u.MustChangePassword ? "/profile?changePassword=1" : back);
            }
            catch (AppException ex)
            {
                return Results.Redirect($"/login?error={Uri.EscapeDataString(ex.Message)}&returnUrl={Uri.EscapeDataString(back)}");
            }
        }).DisableAntiforgery().AllowAnonymous();

        // Đổi dự án đang làm việc: kiểm tra quyền, ghi cookie mới (claim proj) rồi tải lại trang
        app.MapGet("/account/project/{id:guid}", async (Guid id, string? returnUrl, AuthService auth, HttpContext http, ICurrentUser me) =>
        {
            var back = string.IsNullOrEmpty(returnUrl) || !returnUrl.StartsWith('/') || returnUrl.StartsWith("//") ? "/" : returnUrl;
            var uid = me.RequireUserId();
            var u = await auth.GetSessionAsync(uid);
            if (u is null || u.Kind != Modules.Core.Domain.UserKind.Staff || !u.ProjectIds.Contains(id)) return Results.Redirect("/access-denied");
            await auth.SetLastProjectAsync(uid, id);
            var identity = new ClaimsIdentity(Principals.ClaimsOf(u, id), CookieAuthenticationDefaults.AuthenticationScheme, ClaimTypes.Name, ClaimTypes.Role);
            await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
            return Results.Redirect(back);
        }).RequireAuthorization();

        // Đổi ngôn ngữ giao diện: ghi cookie văn hoá + lưu vào cấu hình của người dùng, rồi tải lại trang
        app.MapGet("/account/culture", async (string lang, string? returnUrl, HttpContext http, PreferenceService prefs, ICurrentUser me) =>
        {
            var culture = lang == "en" ? Localization.L10n.English : Localization.L10n.Vietnamese;
            http.Response.Cookies.Append(Microsoft.AspNetCore.Localization.CookieRequestCultureProvider.DefaultCookieName,
                Microsoft.AspNetCore.Localization.CookieRequestCultureProvider.MakeCookieValue(new Microsoft.AspNetCore.Localization.RequestCulture(culture)),
                new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true, SameSite = SameSiteMode.Lax, HttpOnly = false });
            if (me.UserId is not null)
            {
                try
                {
                    var ui = await prefs.GetAsync<Components.Layout.UiSettings>(Components.Layout.UserUi.Key) ?? new();
                    ui.Language = lang == "en" ? "en" : "vi";
                    await prefs.SaveAsync(Components.Layout.UserUi.Key, ui);
                }
                catch { /* cookie vẫn có hiệu lực */ }
            }
            var back = string.IsNullOrEmpty(returnUrl) || !returnUrl.StartsWith('/') || returnUrl.StartsWith("//") ? "/" : returnUrl;
            return Results.Redirect(back);
        }).AllowAnonymous();

        static async Task<IResult> Logout(HttpContext http, AuthService auth, ICurrentUser me)
        {
            if (me.UserId is { } uid) await auth.LogoutAsync(uid, me.UserName);
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Redirect("/login");
        }
        app.MapPost("/account/logout", Logout);
        app.MapGet("/account/logout", Logout);

        // Tải file đính kèm (cookie hoặc JWT)
        app.MapGet("/files/{id:guid}", async (Guid id, AttachmentService files, bool? inline) =>
        {
            var (meta, stream) = await files.OpenAsync(id);
            return Results.File(stream, meta.ContentType, inline == true ? null : meta.FileName, enableRangeProcessing: true);
        }).RequireAuthorization();
    }
}
