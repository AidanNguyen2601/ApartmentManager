using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace ApartmentManager.Modules.Core.Application;

public sealed record SessionUser(Guid Id, string UserName, string FullName, string? Email, string? Phone, Guid? DepartmentId,
    string? DepartmentName, string? PositionName, IReadOnlyList<string> Permissions, int SecurityStamp, bool MustChangePassword,
    UserKind Kind, IReadOnlyList<Guid> ProjectIds, Guid? LastProjectId, IReadOnlyList<BuildingAssignment> Buildings)
{
    /// <summary>Toà được phân công trong dự án; null = mọi toà của dự án.</summary>
    public IReadOnlyList<Guid>? BuildingScope(Guid projectId)
    {
        var list = Buildings.Where(b => b.ProjectId == projectId).Select(b => b.BuildingId).ToList();
        return list.Count == 0 ? null : list;
    }
}

public sealed record BuildingAssignment(Guid BuildingId, Guid ProjectId);

public sealed class AuthService(IAppDbFactory dbf, IPasswordHasher hasher, IClock clock)
{
    public const int MaxFailedLogins = 5;
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);

    /// <param name="kind">Web BQL chỉ cho nhân viên; app chỉ cho cư dân.</param>
    public async Task<SessionUser> LoginAsync(string userName, string password, UserKind kind, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        var name = (userName ?? "").Trim().ToLowerInvariant();
        var channel = kind == UserKind.Staff ? "web" : "app";
        var user = await db.Set<AppUser>().FirstOrDefaultAsync(u => u.UserName == name, ct);
        if (user is null || !user.IsActive)
        {
            await LogAsync(db, AuditActions.LoginFailed, user?.Id, name, new { kenh = channel, lyDo = user is null ? "Không có tài khoản" : "Tài khoản đã khoá" }, ct);
            throw new AppException("Tên đăng nhập hoặc mật khẩu không đúng.");
        }
        if (user.LockedUntil > clock.UtcNow)
        {
            await LogAsync(db, AuditActions.LoginFailed, user.Id, name, new { kenh = channel, lyDo = "Đang tạm khoá do sai mật khẩu nhiều lần" }, ct);
            throw new AppException($"Tài khoản tạm khoá do nhập sai mật khẩu nhiều lần. Thử lại sau {user.LockedUntil.Value.AddHours(7):HH:mm}.");
        }

        if (!hasher.Verify(user.PasswordHash, password ?? ""))
        {
            user.FailedLoginCount++;
            var locked = user.FailedLoginCount >= MaxFailedLogins;
            if (locked)
            {
                user.LockedUntil = clock.UtcNow.Add(LockDuration);
                user.FailedLoginCount = 0;
            }
            AddLog(db, AuditActions.LoginFailed, user.Id, name, new { kenh = channel, lyDo = locked ? "Sai mật khẩu — tạm khoá 15 phút" : "Sai mật khẩu" });
            await db.SaveChangesAsync(ct);
            throw new AppException("Tên đăng nhập hoặc mật khẩu không đúng.");
        }

        if (user.Kind != kind)
            throw new AppException(kind == UserKind.Staff ? "Tài khoản cư dân vui lòng dùng app Cư dân." : "Tài khoản nhân viên vui lòng đăng nhập trên web Ban quản lý.");
        user.FailedLoginCount = 0;
        user.LockedUntil = null;
        user.LastLoginAt = clock.UtcNow;
        AddLog(db, AuditActions.Login, user.Id, user.UserName, new { kenh = channel });
        await db.SaveChangesAsync(ct);
        return (await GetSessionAsync(db, user.Id, ct))!;
    }

    /// <summary>Ghi nhật ký đăng xuất (web).</summary>
    public async Task LogoutAsync(Guid userId, string? userName, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        await LogAsync(db, AuditActions.Logout, userId, userName, new { kenh = "web" }, ct);
    }

    private void AddLog(IAppDb db, string action, Guid? userId, string? userName, object detail) =>
        db.Set<AuditEntry>().Add(new AuditEntry
        {
            At = clock.UtcNow, UserId = userId, UserName = userName is { Length: > 100 } ? userName[..100] : userName,
            Action = action, EntityType = nameof(AppUser), EntityId = userId?.ToString() ?? "",
            Changes = System.Text.Json.JsonSerializer.Serialize(detail)
        });

    private async Task LogAsync(IAppDb db, string action, Guid? userId, string? userName, object detail, CancellationToken ct)
    {
        AddLog(db, action, userId, userName, detail);
        await db.SaveChangesAsync(ct);
    }

    public async Task<SessionUser?> GetSessionAsync(Guid userId, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        return await GetSessionAsync(db, userId, ct);
    }

    private static async Task<SessionUser?> GetSessionAsync(IAppDb db, Guid userId, CancellationToken ct)
    {
        var u = await db.Set<AppUser>().AsNoTracking()
            .Include(x => x.Department).Include(x => x.Position)
            .Include(x => x.Roles).ThenInclude(r => r.Role).Include(x => x.Projects)
            .Include(x => x.Buildings).ThenInclude(b => b.Building)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == userId && x.IsActive, ct);
        if (u is null) return null;
        var perms = u.Kind == UserKind.Resident ? [] : EffectivePermissions(u.Roles.SelectMany(r => r.Role!.Permissions), u.ExtraPermissions, u.DeniedPermissions);
        var projects = perms.Contains(Permissions.ProjectAll)
            ? await db.Set<Project>().Where(p => p.IsActive).OrderBy(p => p.Name).Select(p => p.Id).ToListAsync(ct)
            : u.Projects.Select(p => p.ProjectId).ToList();
        var last = u.LastProjectId is { } l && projects.Contains(l) ? l : projects.FirstOrDefault() is var f && f != Guid.Empty ? f : (Guid?)null;
        var buildings = u.Kind == UserKind.Resident ? [] : u.Buildings.Where(b => b.Building is not null).Select(b => new BuildingAssignment(b.BuildingId, b.Building!.ProjectId)).ToList();
        return new SessionUser(u.Id, u.UserName, u.FullName, u.Email, u.Phone, u.DepartmentId, u.Department?.Name,
            u.Position?.Name, perms, u.SecurityStamp, u.MustChangePassword, u.Kind, projects, last, buildings);
    }

    /// <summary>Quyền hiệu lực = hợp quyền các vai trò + quyền cấp thêm − quyền bị chặn (bỏ mã quyền không còn tồn tại).</summary>
    public static List<string> EffectivePermissions(IEnumerable<string> fromRoles, IEnumerable<string> extra, IEnumerable<string> denied)
    {
        var deny = denied.ToHashSet();
        return fromRoles.Concat(extra).Where(p => !deny.Contains(p) && Permissions.Find(p) is not null).Distinct().Order().ToList();
    }

    public async Task SetLastProjectAsync(Guid userId, Guid projectId, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        await db.Set<AppUser>().Where(u => u.Id == userId).ExecuteUpdateAsync(x => x.SetProperty(u => u.LastProjectId, projectId), ct);
    }

    public async Task ChangePasswordAsync(Guid userId, string current, string newPassword, CancellationToken ct = default)
    {
        PasswordPolicy.Validate(newPassword);
        await using var db = dbf.Create();
        var user = await db.Set<AppUser>().FirstOrDefaultAsync(x => x.Id == userId, ct) ?? throw new NotFoundException("người dùng");
        if (!hasher.Verify(user.PasswordHash, current)) throw new AppException("Mật khẩu hiện tại không đúng.");
        user.PasswordHash = hasher.Hash(newPassword);
        user.MustChangePassword = false;
        user.SecurityStamp++;
        await db.SaveChangesAsync(ct);
    }
}

public static class PasswordPolicy
{
    public static void Validate(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 8)
            throw new ValidationException("Mật khẩu tối thiểu 8 ký tự.");
        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            throw new ValidationException("Mật khẩu phải có cả chữ và số.");
    }
}

public sealed record UserListItem(Guid Id, string UserName, string FullName, string? Email, string? Phone, string? EmployeeCode,
    Guid? DepartmentId, string? DepartmentName, string? PositionName, bool IsActive, DateTime? LastLoginAt, IReadOnlyList<string> Roles, IReadOnlyList<string> Projects,
    int ExtraCount, int DeniedCount, IReadOnlyList<string> Buildings);

public sealed record BuildingOption(Guid Id, string Name, Guid ProjectId, string ProjectName);

public sealed class UserEdit
{
    public Guid? Id { get; set; }
    public string UserName { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? EmployeeCode { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? PositionId { get; set; }
    public bool IsActive { get; set; } = true;
    public List<Guid> RoleIds { get; set; } = [];
    public List<Guid> ProjectIds { get; set; } = [];
    /// <summary>Quyền cấp thêm / chặn riêng cho người này.</summary>
    public List<string> ExtraPermissions { get; set; } = [];
    public List<string> DeniedPermissions { get; set; } = [];
    /// <summary>Toà được phân công (vùng dữ liệu). Dự án không chọn toà nào = mọi toà của dự án đó.</summary>
    public List<Guid> BuildingIds { get; set; } = [];
    /// <summary>Chỉ dùng khi tạo mới.</summary>
    public string? Password { get; set; }
}

public sealed record UserOption(Guid Id, string FullName, string? DepartmentName, string? PositionName)
{
    public override string ToString() => DepartmentName is null ? FullName : $"{FullName} ({DepartmentName})";
}

public sealed class UserAdminService(IAppDbFactory dbf, IPasswordHasher hasher, ICurrentUser me)
{
    public async Task<PagedResult<UserListItem>> ListAsync(string? search, Guid? departmentId, int page, int pageSize = 20, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        var q = db.Set<AppUser>().AsNoTracking().Where(x => x.Kind == UserKind.Staff);
        if (departmentId is { } d) q = q.Where(x => x.DepartmentId == d);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var p = $"%{TextUtil.Normalize(search)}%";
            q = q.Where(x => EF.Functions.ILike(EF.Functions.Unaccent(x.FullName), p) || EF.Functions.ILike(x.UserName, p)
                             || (x.Email != null && EF.Functions.ILike(x.Email, p)) || (x.EmployeeCode != null && EF.Functions.ILike(x.EmployeeCode, p)));
        }
        return await q.OrderBy(x => x.FullName)
            .Select(x => new UserListItem(x.Id, x.UserName, x.FullName, x.Email, x.Phone, x.EmployeeCode, x.DepartmentId,
                x.Department!.Name, x.Position!.Name, x.IsActive, x.LastLoginAt, x.Roles.Select(r => r.Role!.Name).ToList(), x.Projects.Select(p => p.Project!.Name).ToList(),
                x.ExtraPermissions.Count, x.DeniedPermissions.Count, x.Buildings.Select(b => b.Building!.Name).ToList()))
            .ToPagedAsync(page, pageSize, ct);
    }

    /// <summary>Nhân viên của dự án hiện tại (để phân công phản ánh, bảo trì...).</summary>
    public async Task<List<UserOption>> OptionsAsync(CancellationToken ct = default)
    {
        var pid = me.ProjectId;
        await using var db = dbf.Create();
        return await db.Set<AppUser>().AsNoTracking()
            .Where(x => x.IsActive && x.Kind == UserKind.Staff && (pid == null || x.Projects.Any(p => p.ProjectId == pid) || x.Roles.Any(r => r.Role!.Permissions.Contains(Permissions.ProjectAll))))
            .OrderBy(x => x.FullName)
            .Select(x => new UserOption(x.Id, x.FullName, x.Department!.Name, x.Position!.Name)).ToListAsync(ct);
    }

    public async Task<UserEdit> GetAsync(Guid id, CancellationToken ct = default)
    {
        me.Require(Permissions.AdminUsers);
        await using var db = dbf.Create();
        var u = await db.Set<AppUser>().AsNoTracking().Include(x => x.Roles).Include(x => x.Projects).Include(x => x.Buildings).AsSplitQuery().FirstOrDefaultAsync(x => x.Id == id && x.Kind == UserKind.Staff, ct)
                ?? throw new NotFoundException("người dùng");
        return new UserEdit
        {
            Id = u.Id, UserName = u.UserName, FullName = u.FullName, Email = u.Email, Phone = u.Phone, EmployeeCode = u.EmployeeCode,
            DepartmentId = u.DepartmentId, PositionId = u.PositionId, IsActive = u.IsActive, RoleIds = u.Roles.Select(r => r.RoleId).ToList(),
            ProjectIds = u.Projects.Select(p => p.ProjectId).ToList(), ExtraPermissions = [.. u.ExtraPermissions], DeniedPermissions = [.. u.DeniedPermissions],
            BuildingIds = u.Buildings.Select(b => b.BuildingId).ToList()
        };
    }

    public async Task<Guid> SaveAsync(UserEdit m, CancellationToken ct = default)
    {
        me.Require(Permissions.AdminUsers);
        var g = new Guard().NotEmpty(m.UserName, nameof(m.UserName), "Tên đăng nhập").NotEmpty(m.FullName, nameof(m.FullName), "Họ tên")
            .MaxLength(m.UserName, 100, nameof(m.UserName), "Tên đăng nhập");
        g.Require(string.IsNullOrEmpty(m.UserName) || System.Text.RegularExpressions.Regex.IsMatch(m.UserName.Trim(), "^[a-zA-Z0-9._-]+$"),
            nameof(m.UserName), "Tên đăng nhập chỉ gồm chữ không dấu, số, dấu chấm, gạch.");
        g.ThrowIfInvalid();

        await using var db = dbf.Create();
        var name = m.UserName.Trim().ToLowerInvariant();
        if (await db.Set<AppUser>().AnyAsync(x => x.UserName == name && x.Id != m.Id, ct))
            throw new ValidationException("Tên đăng nhập đã tồn tại.");

        AppUser u;
        string? accessBefore = null;
        if (m.Id is null)
        {
            PasswordPolicy.Validate(m.Password);
            u = new AppUser { PasswordHash = hasher.Hash(m.Password!), MustChangePassword = true };
            db.Set<AppUser>().Add(u);
        }
        else
        {
            u = await db.Set<AppUser>().Include(x => x.Roles).Include(x => x.Projects).Include(x => x.Buildings).AsSplitQuery().FirstOrDefaultAsync(x => x.Id == m.Id && x.Kind == UserKind.Staff, ct) ?? throw new NotFoundException("người dùng");
            if (u.Id == me.UserId && !m.IsActive) throw new ValidationException("Không thể tự khoá tài khoản của mình.");
            if (u.IsActive != m.IsActive) u.SecurityStamp++;
            accessBefore = AccessSignature(u);
        }

        u.UserName = name;
        u.FullName = m.FullName.Trim();
        u.Email = TextUtil.Trim(m.Email);
        u.Phone = TextUtil.Trim(m.Phone);
        u.EmployeeCode = TextUtil.Trim(m.EmployeeCode);
        u.DepartmentId = m.DepartmentId;
        u.PositionId = m.PositionId;
        u.IsActive = m.IsActive;

        var newRoles = m.RoleIds.Distinct().ToHashSet();
        u.Roles.RemoveAll(r => !newRoles.Contains(r.RoleId));
        foreach (var rid in newRoles.Where(r => u.Roles.All(x => x.RoleId != r)))
            u.Roles.Add(new UserRole { UserId = u.Id, RoleId = rid });

        var newProjects = m.ProjectIds.Distinct().ToHashSet();
        u.Projects.RemoveAll(p => !newProjects.Contains(p.ProjectId));
        foreach (var pid in newProjects.Where(p => u.Projects.All(x => x.ProjectId != p)))
            u.Projects.Add(new UserProject { UserId = u.Id, ProjectId = pid });

        // Quyền riêng: chỉ mã quyền hợp lệ; một quyền vừa cấp vừa chặn thì chặn thắng
        var denied = m.DeniedPermissions.Where(p => Permissions.Find(p) is not null).Distinct().Order().ToList();
        var extra = m.ExtraPermissions.Where(p => Permissions.Find(p) is not null && !denied.Contains(p)).Distinct().Order().ToList();
        if (u.Id == me.UserId && denied.Any(p => p is Permissions.AdminUsers or Permissions.AdminRoles))
            throw new ValidationException("Không thể tự chặn quyền quản trị người dùng / phân quyền của chính mình.");
        u.ExtraPermissions = extra;
        u.DeniedPermissions = denied;

        // Vùng dữ liệu: toà phải thuộc dự án được phân công (hoặc người dùng làm việc với mọi dự án)
        var rolePerms = await db.Set<AppRole>().Where(r => newRoles.Contains(r.Id)).SelectMany(r => r.Permissions).ToListAsync(ct);
        var allProjects = AuthService.EffectivePermissions(rolePerms, extra, denied).Contains(Permissions.ProjectAll);
        var wanted = m.BuildingIds.Distinct().ToList();
        var valid = await db.Set<Building>().Where(b => wanted.Contains(b.Id) && (allProjects || newProjects.Contains(b.ProjectId))).Select(b => b.Id).ToListAsync(ct);
        if (valid.Count != wanted.Count) throw new ValidationException("Có toà nhà không thuộc dự án được phân công. Bỏ chọn toà đó hoặc phân công thêm dự án.");
        u.Buildings.RemoveAll(b => !valid.Contains(b.BuildingId));
        foreach (var bid in valid.Where(b => u.Buildings.All(x => x.BuildingId != b)))
            u.Buildings.Add(new UserBuilding { UserId = u.Id, BuildingId = bid });

        // Đổi vai trò / quyền / dự án / toà: buộc đăng nhập lại để quyền mới có hiệu lực ngay
        if (accessBefore is not null && accessBefore != AccessSignature(u)) u.SecurityStamp++;

        await db.SaveChangesAsync(ct);
        return u.Id;
    }

    private static string AccessSignature(AppUser u) => string.Join("|",
        string.Join(",", u.Roles.Select(r => r.RoleId).Order()), string.Join(",", u.Projects.Select(p => p.ProjectId).Order()),
        string.Join(",", u.ExtraPermissions.Order()), string.Join(",", u.DeniedPermissions.Order()), string.Join(",", u.Buildings.Select(b => b.BuildingId).Order()));

    /// <summary>Mọi toà của các dự án (để chọn vùng dữ liệu khi phân quyền).</summary>
    public async Task<List<BuildingOption>> BuildingOptionsAsync(CancellationToken ct = default)
    {
        me.Require(Permissions.AdminUsers);
        await using var db = dbf.Create();
        return await db.Set<Building>().AsNoTracking()
            .Join(db.Set<Project>(), b => b.ProjectId, p => p.Id, (b, p) => new { b, p })
            .OrderBy(x => x.p.Name).ThenBy(x => x.b.SortOrder).ThenBy(x => x.b.Code)
            .Select(x => new BuildingOption(x.b.Id, x.b.Name, x.p.Id, x.p.Name)).ToListAsync(ct);
    }

    public async Task ResetPasswordAsync(Guid userId, string newPassword, CancellationToken ct = default)
    {
        me.Require(Permissions.AdminUsers);
        PasswordPolicy.Validate(newPassword);
        await using var db = dbf.Create();
        var u = await db.Set<AppUser>().FirstOrDefaultAsync(x => x.Id == userId, ct) ?? throw new NotFoundException("người dùng");
        u.PasswordHash = hasher.Hash(newPassword);
        u.MustChangePassword = true;
        u.LockedUntil = null;
        u.FailedLoginCount = 0;
        u.SecurityStamp++;
        await db.SaveChangesAsync(ct);
    }
}

public sealed record RoleItem(Guid Id, string Code, string Name, string? Description, bool IsSystem, List<string> Permissions, int UserCount);

public sealed class RoleService(IAppDbFactory dbf, ICurrentUser me)
{
    public async Task<List<RoleItem>> ListAsync(CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        var counts = await db.Set<UserRole>().GroupBy(x => x.RoleId).Select(g => new { g.Key, C = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.C, ct);
        var roles = await db.Set<AppRole>().AsNoTracking().OrderBy(x => x.Name).ToListAsync(ct);
        return roles.Select(r => new RoleItem(r.Id, r.Code, r.Name, r.Description, r.IsSystem, r.Permissions, counts.GetValueOrDefault(r.Id))).ToList();
    }

    public async Task SaveAsync(RoleItem m, CancellationToken ct = default)
    {
        me.Require(Permissions.AdminRoles);
        new Guard().NotEmpty(m.Code, "Code", "Mã vai trò").NotEmpty(m.Name, "Name", "Tên vai trò").ThrowIfInvalid();
        var valid = Permissions.All.Select(p => p.Code).ToHashSet();
        await using var db = dbf.Create();
        var role = m.Id == Guid.Empty ? null : await db.Set<AppRole>().FirstOrDefaultAsync(x => x.Id == m.Id, ct);
        if (role is null)
        {
            if (await db.Set<AppRole>().AnyAsync(x => x.Code == m.Code.Trim(), ct)) throw new ValidationException("Mã vai trò đã tồn tại.");
            role = new AppRole { Code = m.Code.Trim() };
            db.Set<AppRole>().Add(role);
        }
        role.Name = m.Name.Trim();
        role.Description = TextUtil.Trim(m.Description);
        // Vai trò Quản trị luôn đủ mọi quyền (tránh tự khoá hệ thống)
        role.Permissions = role.Code == "ADMIN" ? [.. valid.Order()] : m.Permissions.Where(valid.Contains).Distinct().Order().ToList();
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        me.Require(Permissions.AdminRoles);
        await using var db = dbf.Create();
        var role = await db.Set<AppRole>().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("vai trò");
        if (role.IsSystem) throw new AppException("Không xoá được vai trò hệ thống.");
        db.Set<AppRole>().Remove(role);
        await db.SaveChangesAsync(ct);
    }
}

public sealed class DirectoryService(IAppDbFactory dbf) : IDirectory
{
    public async Task<IReadOnlyList<Guid>> StaffWithPermissionAsync(Guid projectId, string permission, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        return await db.Set<AppUser>().Where(u => u.IsActive && u.Kind == UserKind.Staff
                && (u.Roles.Any(r => r.Role!.Permissions.Contains(permission)) || u.ExtraPermissions.Contains(permission)) && !u.DeniedPermissions.Contains(permission)
                && (u.Projects.Any(p => p.ProjectId == projectId) || u.Roles.Any(r => r.Role!.Permissions.Contains(Permissions.ProjectAll))))
            .Select(u => u.Id).ToListAsync(ct);
    }

    public async Task<Dictionary<Guid, string>> NamesAsync(IEnumerable<Guid> userIds, CancellationToken ct = default)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0) return [];
        await using var db = dbf.Create();
        return await db.Set<AppUser>().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
    }
}
