using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ApartmentManager.Modules.Core.Application;
using ApartmentManager.SharedKernel;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace ApartmentManager.Web.Security;

public static class ClaimNames
{
    public const string UserId = "uid";
    public const string Department = "dept";
    public const string Permission = "perm";
    public const string Stamp = "stamp";
    public const string FullName = "fullname";
    public const string Kind = "kind";            // staff | resident
    public const string Project = "proj";         // dự án đang làm việc (nhân viên)
    public const string Projects = "projects";    // các dự án được phân công
    public const string Building = "bld";         // toà được phân công trong dự án hiện tại (không có = mọi toà)
}

public static class Principals
{
    /// <summary>Dự án mặc định khi đăng nhập: dự án làm việc gần nhất nếu còn quyền, không thì dự án đầu tiên.</summary>
    public static Guid? DefaultProject(SessionUser u) =>
        u.LastProjectId is { } p && u.ProjectIds.Contains(p) ? p : u.ProjectIds.Count > 0 ? u.ProjectIds[0] : null;

    public static List<Claim> ClaimsOf(SessionUser u, Guid? project = null)
    {
        var claims = new List<Claim>
        {
            new(ClaimNames.UserId, u.Id.ToString()),
            new(ClaimTypes.NameIdentifier, u.Id.ToString()),
            new(ClaimTypes.Name, u.UserName),
            new(ClaimNames.FullName, u.FullName),
            new(ClaimNames.Stamp, u.SecurityStamp.ToString()),
        };
        if (u.DepartmentId is { } d) claims.Add(new(ClaimNames.Department, d.ToString()));
        claims.AddRange(u.Permissions.Select(p => new Claim(ClaimNames.Permission, p)));
        claims.Add(new(ClaimNames.Kind, u.Kind == Modules.Core.Domain.UserKind.Resident ? "resident" : "staff"));
        if (u.Kind == Modules.Core.Domain.UserKind.Staff)
        {
            claims.AddRange(u.ProjectIds.Select(p => new Claim(ClaimNames.Projects, p.ToString())));
            var current = project is { } x && u.ProjectIds.Contains(x) ? x : DefaultProject(u);
            if (current is { } c)
            {
                claims.Add(new(ClaimNames.Project, c.ToString()));
                claims.AddRange((u.BuildingScope(c) ?? []).Select(b => new Claim(ClaimNames.Building, b.ToString())));
            }
        }
        return claims;
    }
}

/// <summary>
/// Người dùng hiện tại. Request HTTP (API, trang tĩnh): lấy từ HttpContext.
/// Phiên Blazor Server: HttpContext không còn, CircuitHandler gán Principal khi mở phiên.
/// </summary>
public sealed class CurrentUser(IHttpContextAccessor http) : ICurrentUser
{
    private ClaimsPrincipal? _circuitPrincipal;
    private HashSet<string>? _perms;

    private Guid[]? _buildings;
    private bool _buildingsRead;

    public void SetPrincipal(ClaimsPrincipal principal) { _circuitPrincipal = principal; _perms = null; _buildingsRead = false; }

    private ClaimsPrincipal? P => _circuitPrincipal ?? http.HttpContext?.User;

    public Guid? UserId => Guid.TryParse(P?.FindFirst(ClaimNames.UserId)?.Value, out var g) ? g : null;
    public string? UserName => P?.Identity?.Name;
    public string? FullName => P?.FindFirst(ClaimNames.FullName)?.Value;
    public Guid? DepartmentId => Guid.TryParse(P?.FindFirst(ClaimNames.Department)?.Value, out var g) ? g : null;
    public bool IsAuthenticated => P?.Identity?.IsAuthenticated == true && UserId != null;
    public IReadOnlySet<string> Permissions => _perms ??= P?.FindAll(ClaimNames.Permission).Select(c => c.Value).ToHashSet() ?? [];
    public bool HasPermission(string permission) => IsAuthenticated && Permissions.Contains(permission);
    public bool IsResident => IsAuthenticated && P?.FindFirst(ClaimNames.Kind)?.Value == "resident";
    public Guid? ProjectId => !IsResident && Guid.TryParse(P?.FindFirst(ClaimNames.Project)?.Value, out var g) ? g : null;
    public IReadOnlyList<Guid>? BuildingScope
    {
        get
        {
            if (_buildingsRead) return _buildings;
            var list = IsResident ? [] : P?.FindAll(ClaimNames.Building).Select(c => Guid.TryParse(c.Value, out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty).ToArray() ?? [];
            _buildings = list.Length == 0 ? null : list;
            _buildingsRead = true;
            return _buildings;
        }
    }
    public bool CanAccessProject(Guid projectId) =>
        IsAuthenticated && !IsResident && (P?.FindAll(ClaimNames.Projects).Any(c => c.Value == projectId.ToString()) == true);
}

public sealed class UserCircuitHandler(AuthenticationStateProvider asp, ICurrentUser user) : CircuitHandler, IDisposable
{
    public override Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken ct)
    {
        asp.AuthenticationStateChanged += OnChanged;
        return Apply(asp.GetAuthenticationStateAsync());
    }

    private void OnChanged(Task<AuthenticationState> task) => _ = Apply(task);

    private async Task Apply(Task<AuthenticationState> task)
    {
        var state = await task;
        if (user is CurrentUser cu) cu.SetPrincipal(state.User);
    }

    public void Dispose() => asp.AuthenticationStateChanged -= OnChanged;
}

/// <summary>Kiểm tra phiên cookie còn hợp lệ (tài khoản bị khoá / đổi mật khẩu → đăng xuất). Có cache 1 phút.</summary>
public sealed class CookieValidator(AuthService auth, IMemoryCache cache)
{
    public async Task ValidateAsync(CookieValidatePrincipalContext ctx)
    {
        var p = ctx.Principal;
        if (!Guid.TryParse(p?.FindFirst(ClaimNames.UserId)?.Value, out var uid)) { ctx.RejectPrincipal(); return; }
        var stamp = p!.FindFirst(ClaimNames.Stamp)?.Value;
        var current = await cache.GetOrCreateAsync($"stamp:{uid}", async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1);
            return (await auth.GetSessionAsync(uid))?.SecurityStamp.ToString();
        });
        if (current is null || current != stamp) ctx.RejectPrincipal();
    }
}

public sealed class JwtOptions
{
    public string Issuer { get; set; } = "ApartmentManager";
    public string Audience { get; set; } = "ApartmentManager.Mobile";
    /// <summary>Khoá bí mật ≥ 32 ký tự. BẮT BUỘC đổi khi triển khai (biến môi trường Jwt__Key).</summary>
    public string Key { get; set; } = "";
    public int AccessTokenHours { get; set; } = 12;
}

public sealed class JwtTokenService(IOptions<JwtOptions> opt)
{
    public (string Token, DateTime ExpiresAt) Create(SessionUser u)
    {
        var o = opt.Value;
        var expires = DateTime.UtcNow.AddHours(o.AccessTokenHours);
        var creds = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(o.Key)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(o.Issuer, o.Audience, Principals.ClaimsOf(u), DateTime.UtcNow, expires, creds);
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    public static TokenValidationParameters Validation(JwtOptions o) => new()
    {
        ValidateIssuer = true, ValidIssuer = o.Issuer,
        ValidateAudience = true, ValidAudience = o.Audience,
        ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(o.Key)),
        ValidateLifetime = true, ClockSkew = TimeSpan.FromMinutes(2),
        NameClaimType = ClaimTypes.Name
    };
}
