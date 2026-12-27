using ApartmentManager.Modules.Core.Application;
using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApartmentManager.Modules.Residents;

public enum Gender { Unknown = 0, Male = 1, Female = 2 }
public enum MemberRole { Owner = 0, Family = 1, Tenant = 2, Other = 3 }
public enum VehicleType { Bicycle = 0, Motorbike = 1, EBike = 2, Car = 3 }
public enum VehicleStatus { Active = 0, Suspended = 1, Cancelled = 2 }

/// <summary>Cư dân (một người). Có thể gắn với nhiều căn hộ; có thể có tài khoản app.</summary>
public class Resident : Entity
{
    public Guid ProjectId { get; set; }
    public string FullName { get; set; } = "";
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public Gender Gender { get; set; }
    public string? IdNumber { get; set; }              // CCCD/hộ chiếu — chỉ người có quyền quản lý cư dân xem đầy đủ
    public string? Nationality { get; set; } = "Việt Nam";
    public Guid? UserId { get; set; }                  // tài khoản app cư dân
    public string? Note { get; set; }
}

/// <summary>Nhân khẩu của căn hộ: ai ở căn nào, quan hệ gì, từ khi nào.</summary>
public class ApartmentMember : Entity
{
    public Guid ApartmentId { get; set; }
    public Apartment? Apartment { get; set; }
    public Guid ResidentId { get; set; }
    public Resident? Resident { get; set; }
    public MemberRole Role { get; set; }
    public bool IsHouseholder { get; set; }            // chủ hộ / người liên hệ chính
    public DateOnly? MoveInDate { get; set; }
    public DateOnly? MoveOutDate { get; set; }
    public bool ResidenceRegistered { get; set; }      // đã đăng ký tạm trú / thường trú
}

public class Vehicle : Entity
{
    public Guid ProjectId { get; set; }
    public Guid ApartmentId { get; set; }
    public Apartment? Apartment { get; set; }
    public VehicleType Type { get; set; }
    public string Plate { get; set; } = "";
    public string? Brand { get; set; }
    public string? Color { get; set; }
    public string? CardNo { get; set; }                // thẻ gửi xe
    public VehicleStatus Status { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? Note { get; set; }
}

public static class ResidentsModel
{
    public static void Configure(ModelBuilder mb)
    {
        mb.Entity<Resident>(e =>
        {
            e.ToTable("residents", "resident");
            e.HasIndex(x => new { x.ProjectId, x.Phone });
            e.HasIndex(x => x.UserId).IsUnique().HasFilter("user_id IS NOT NULL");
            e.Property(x => x.FullName).HasMaxLength(200);
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.IdNumber).HasMaxLength(20);
            e.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
        });
        mb.Entity<ApartmentMember>(e =>
        {
            e.ToTable("apartment_members", "resident");
            e.HasIndex(x => new { x.ApartmentId, x.ResidentId });
            e.HasOne(x => x.Apartment).WithMany().HasForeignKey(x => x.ApartmentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Resident).WithMany().HasForeignKey(x => x.ResidentId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<Vehicle>(e =>
        {
            e.ToTable("vehicles", "resident");
            e.HasIndex(x => new { x.ProjectId, x.Plate });
            e.HasIndex(x => new { x.ProjectId, x.CardNo }).IsUnique().HasFilter("card_no IS NOT NULL AND status = 0");
            e.Property(x => x.Plate).HasMaxLength(20);
            e.Property(x => x.CardNo).HasMaxLength(30);
            e.HasOne(x => x.Apartment).WithMany().HasForeignKey(x => x.ApartmentId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

// ============================== SERVICE ==============================

public sealed record ResidentListItem(Guid Id, string FullName, string? Phone, string? Email, string? IdMasked, string Apartments, bool HasAppAccount, bool AppActive);
public sealed record MemberView(Guid Id, Guid ApartmentId, string ApartmentCode, Guid ResidentId, string FullName, string? Phone, MemberRole Role,
    bool IsHouseholder, DateOnly? MoveInDate, DateOnly? MoveOutDate, bool ResidenceRegistered, bool HasAppAccount);
public sealed record VehicleView(Guid Id, Guid ApartmentId, string ApartmentCode, VehicleType Type, string Plate, string? Brand, string? Color, string? CardNo,
    VehicleStatus Status, DateOnly StartDate, DateOnly? EndDate, string? Note);
public sealed record ResidentDetail(Resident Resident, string? IdDisplay, List<MemberView> Apartments, string? AppUserName, bool AppActive);
public sealed record MyApartment(Guid ApartmentId, string Code, Guid ProjectId, string ProjectName, string BuildingName, decimal Area, MemberRole Role, bool IsHouseholder, string? Hotline);

public sealed class ResidentService(IAppDbFactory dbf, ICurrentUser me, IPasswordHasher hasher, IClock clock)
{
    public static string RoleName(MemberRole r) => r switch { MemberRole.Owner => "Chủ sở hữu", MemberRole.Family => "Người nhà", MemberRole.Tenant => "Người thuê", _ => "Khác" };
    public static string VehicleName(VehicleType t) => t switch { VehicleType.Bicycle => "Xe đạp", VehicleType.Motorbike => "Xe máy", VehicleType.EBike => "Xe điện", _ => "Ô tô" };
    public static string FeeCodeOf(VehicleType t) => t switch
    {
        VehicleType.Bicycle => "PARKING_BICYCLE", VehicleType.Motorbike => "PARKING_MOTORBIKE", VehicleType.EBike => "PARKING_EBIKE", _ => "PARKING_CAR"
    };

    private string? ShowId(string? id) => me.HasPermission(Permissions.ResidentManage) ? id : TextUtil.Mask(id);

    /// <summary>Vùng dữ liệu theo toà: cư dân chưa thuộc căn hộ nào, hoặc từng thuộc một căn trong toà được phân công.</summary>
    private IQueryable<Resident> ScopeResidents(IAppDb db, IQueryable<Resident> q) => db.ApartmentIds(me) is { } ids
        ? q.Where(r => !db.Set<ApartmentMember>().Any(m => m.ResidentId == r.Id) || db.Set<ApartmentMember>().Any(m => m.ResidentId == r.Id && ids.Contains(m.ApartmentId)))
        : q;

    private async Task EnsureResidentAsync(IAppDb db, Guid residentId, CancellationToken ct)
    {
        if (db.ApartmentIds(me) is null) return;
        if (!await ScopeResidents(db, db.Set<Resident>().Where(r => r.Id == residentId)).AnyAsync(ct)) throw new ForbiddenException(DataScope.OutOfScope);
    }

    public async Task<PagedResult<ResidentListItem>> ListAsync(string? search, Guid? apartmentId, int page, int pageSize = 30, CancellationToken ct = default)
    {
        me.Require(Permissions.ResidentView);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var q = ScopeResidents(db, db.Set<Resident>().AsNoTracking().Where(r => r.ProjectId == pid));
        if (apartmentId is { } a) q = q.Where(r => db.Set<ApartmentMember>().Any(m => m.ResidentId == r.Id && m.ApartmentId == a));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var p = $"%{TextUtil.Normalize(search)}%";
            q = q.Where(r => EF.Functions.ILike(EF.Functions.Unaccent(r.FullName), p) || (r.Phone != null && EF.Functions.ILike(r.Phone, p))
                             || db.Set<ApartmentMember>().Any(m => m.ResidentId == r.Id && EF.Functions.ILike(m.Apartment!.Code, p)));
        }
        var paged = await q.OrderBy(r => r.FullName)
            .Select(r => new
            {
                r.Id, r.FullName, r.Phone, r.Email, r.IdNumber, r.UserId,
                Apts = db.Set<ApartmentMember>().Where(m => m.ResidentId == r.Id && m.MoveOutDate == null).Select(m => m.Apartment!.Code).ToList(),
                Active = db.Set<AppUser>().Any(u => u.Id == r.UserId && u.IsActive)
            }).ToPagedAsync(page, pageSize, ct);
        return new PagedResult<ResidentListItem>(paged.Items.Select(r => new ResidentListItem(r.Id, r.FullName, r.Phone, r.Email, TextUtil.Mask(r.IdNumber),
            string.Join(", ", r.Apts), r.UserId != null, r.Active)).ToList(), paged.Total, paged.Page, paged.PageSize);
    }

    public async Task<ResidentDetail> GetAsync(Guid id, CancellationToken ct = default)
    {
        me.Require(Permissions.ResidentView);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var r = await db.Set<Resident>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.ProjectId == pid, ct) ?? throw new NotFoundException("cư dân");
        await EnsureResidentAsync(db, id, ct);
        var apts = await Members(db, m => m.ResidentId == id).ToListAsync(ct);
        var user = r.UserId is { } uid ? await db.Set<AppUser>().AsNoTracking().FirstOrDefaultAsync(u => u.Id == uid, ct) : null;
        return new ResidentDetail(r, ShowId(r.IdNumber), apts, user?.UserName, user?.IsActive == true);
    }

    private static IQueryable<MemberView> Members(IAppDb db, System.Linq.Expressions.Expression<Func<ApartmentMember, bool>> filter) => db.Set<ApartmentMember>().AsNoTracking()
        .Where(filter).OrderBy(m => m.MoveOutDate != null).ThenBy(m => m.Role).ThenByDescending(m => m.IsHouseholder)
        .Select(m => new MemberView(m.Id, m.ApartmentId, m.Apartment!.Code, m.ResidentId, m.Resident!.FullName, m.Resident.Phone, m.Role, m.IsHouseholder,
            m.MoveInDate, m.MoveOutDate, m.ResidenceRegistered, m.Resident.UserId != null));

    public async Task<List<MemberView>> MembersOfApartmentAsync(Guid apartmentId, CancellationToken ct = default)
    {
        me.Require(Permissions.ResidentView);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        if (!await db.Set<Apartment>().AnyAsync(a => a.Id == apartmentId && a.ProjectId == pid, ct)) throw new NotFoundException("căn hộ");
        await db.EnsureApartmentAsync(me, apartmentId, ct);
        return await Members(db, m => m.ApartmentId == apartmentId).ToListAsync(ct);
    }

    public async Task<Guid> SaveAsync(Resident m, CancellationToken ct = default)
    {
        me.Require(Permissions.ResidentManage);
        var pid = me.RequireProject();
        new Guard().NotEmpty(m.FullName, "FullName", "Họ tên")
            .Require(m.Phone is null || System.Text.RegularExpressions.Regex.IsMatch(m.Phone.Trim(), @"^(\+?84|0)\d{9,10}$"), "Phone", "Số điện thoại không hợp lệ (VD 0903123456).")
            .Require(m.IdNumber is null || System.Text.RegularExpressions.Regex.IsMatch(m.IdNumber.Trim(), @"^[0-9A-Za-z]{8,12}$"), "IdNumber", "Số CCCD/hộ chiếu 8–12 ký tự.")
            .Require(m.DateOfBirth is null || m.DateOfBirth < clock.Today, "DateOfBirth", "Ngày sinh không hợp lệ.")
            .ThrowIfInvalid();
        await using var db = dbf.Create();
        var e = await db.Set<Resident>().FirstOrDefaultAsync(x => x.Id == m.Id && x.ProjectId == pid, ct);
        if (e is not null) await EnsureResidentAsync(db, e.Id, ct);
        if (e is null) { e = new Resident { ProjectId = pid }; db.Set<Resident>().Add(e); }
        e.FullName = m.FullName.Trim(); e.Phone = NormalizePhone(m.Phone); e.Email = TextUtil.Trim(m.Email); e.DateOfBirth = m.DateOfBirth;
        e.Gender = m.Gender; e.IdNumber = TextUtil.Trim(m.IdNumber)?.ToUpperInvariant(); e.Nationality = TextUtil.Trim(m.Nationality); e.Note = TextUtil.Trim(m.Note);
        await db.SaveChangesAsync(ct);
        return e.Id;
    }

    public static string? NormalizePhone(string? p)
    {
        var t = TextUtil.Trim(p)?.Replace(" ", "").Replace(".", "").Replace("-", "");
        if (t is null) return null;
        if (t.StartsWith("+84")) t = "0" + t[3..];
        else if (t.StartsWith("84") && t.Length == 11) t = "0" + t[2..];
        return t;
    }

    /// <summary>Thêm / sửa nhân khẩu của căn hộ. Chủ hộ: mỗi căn chỉ một người.</summary>
    public async Task SaveMemberAsync(ApartmentMember m, CancellationToken ct = default)
    {
        me.Require(Permissions.ResidentManage);
        var pid = me.RequireProject();
        new Guard().Require(m.MoveOutDate is null || m.MoveInDate is null || m.MoveOutDate >= m.MoveInDate, "MoveOutDate", "Ngày chuyển đi phải sau ngày chuyển đến.").ThrowIfInvalid();
        await using var db = dbf.Create();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var apt = await db.Set<Apartment>().FirstOrDefaultAsync(a => a.Id == m.ApartmentId && a.ProjectId == pid, ct) ?? throw new NotFoundException("căn hộ");
        await db.EnsureApartmentAsync(me, apt.Id, ct);
        if (!await db.Set<Resident>().AnyAsync(r => r.Id == m.ResidentId && r.ProjectId == pid, ct)) throw new NotFoundException("cư dân");
        var e = await db.Set<ApartmentMember>().FirstOrDefaultAsync(x => x.Id == m.Id, ct);
        if (e is null)
        {
            if (await db.Set<ApartmentMember>().AnyAsync(x => x.ApartmentId == m.ApartmentId && x.ResidentId == m.ResidentId && x.MoveOutDate == null, ct))
                throw new ValidationException("Cư dân đã có trong căn hộ này.");
            e = new ApartmentMember { ApartmentId = m.ApartmentId, ResidentId = m.ResidentId };
            db.Set<ApartmentMember>().Add(e);
        }
        e.Role = m.Role; e.IsHouseholder = m.IsHouseholder && m.MoveOutDate == null; e.MoveInDate = m.MoveInDate; e.MoveOutDate = m.MoveOutDate; e.ResidenceRegistered = m.ResidenceRegistered;
        if (e.IsHouseholder)
            await db.Set<ApartmentMember>().Where(x => x.ApartmentId == m.ApartmentId && x.Id != e.Id && x.IsHouseholder).ExecuteUpdateAsync(s => s.SetProperty(x => x.IsHouseholder, false), ct);
        // trạng thái căn hộ theo nhân khẩu đang ở
        await db.SaveChangesAsync(ct);
        var active = await db.Set<ApartmentMember>().Where(x => x.ApartmentId == apt.Id && x.MoveOutDate == null).Select(x => x.Role).ToListAsync(ct);
        if (apt.Status != ApartmentStatus.Renovating)
            apt.Status = active.Count == 0 ? ApartmentStatus.Vacant : active.Contains(MemberRole.Tenant) && !active.Contains(MemberRole.Owner) ? ApartmentStatus.Rented : ApartmentStatus.Occupied;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task RemoveMemberAsync(Guid memberId, CancellationToken ct = default)
    {
        me.Require(Permissions.ResidentDelete);
        await using var db = dbf.Create();
        var m = await db.Set<ApartmentMember>().Include(x => x.Apartment).FirstOrDefaultAsync(x => x.Id == memberId, ct) ?? throw new NotFoundException("nhân khẩu");
        if (m.Apartment!.ProjectId != me.RequireProject()) throw new ForbiddenException();
        await db.EnsureApartmentAsync(me, m.ApartmentId, ct);
        db.Set<ApartmentMember>().Remove(m);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Cấp tài khoản app cho cư dân: tên đăng nhập = số điện thoại. Trả về mật khẩu tạm.</summary>
    public async Task<(string UserName, string Password)> CreateAppAccountAsync(Guid residentId, CancellationToken ct = default)
    {
        me.Require(Permissions.ResidentManage);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var r = await db.Set<Resident>().FirstOrDefaultAsync(x => x.Id == residentId && x.ProjectId == pid, ct) ?? throw new NotFoundException("cư dân");
        await EnsureResidentAsync(db, r.Id, ct);
        if (r.Phone is null) throw new ValidationException("Cư dân chưa có số điện thoại (dùng làm tên đăng nhập).");
        if (!await db.Set<ApartmentMember>().AnyAsync(m => m.ResidentId == r.Id && m.MoveOutDate == null, ct)) throw new ValidationException("Cư dân chưa thuộc căn hộ nào.");
        var password = NewPassword();
        AppUser? u = r.UserId is { } uid ? await db.Set<AppUser>().FirstOrDefaultAsync(x => x.Id == uid, ct) : null;
        if (u is null)
        {
            if (await db.Set<AppUser>().AnyAsync(x => x.UserName == r.Phone, ct)) throw new ValidationException($"Số điện thoại {r.Phone} đã được dùng cho một tài khoản khác.");
            u = new AppUser { UserName = r.Phone, Kind = UserKind.Resident };
            db.Set<AppUser>().Add(u);
            r.UserId = u.Id;
        }
        u.FullName = r.FullName; u.Email = r.Email; u.Phone = r.Phone; u.IsActive = true; u.MustChangePassword = true;
        u.PasswordHash = hasher.Hash(password); u.SecurityStamp++; u.FailedLoginCount = 0; u.LockedUntil = null;
        await db.SaveChangesAsync(ct);
        return (u.UserName, password);
    }

    public async Task SetAppAccountActiveAsync(Guid residentId, bool active, CancellationToken ct = default)
    {
        me.Require(Permissions.ResidentManage);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var r = await db.Set<Resident>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == residentId && x.ProjectId == pid, ct) ?? throw new NotFoundException("cư dân");
        await EnsureResidentAsync(db, r.Id, ct);
        if (r.UserId is null) throw new AppException("Cư dân chưa có tài khoản app.");
        await db.Set<AppUser>().Where(u => u.Id == r.UserId).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, active).SetProperty(u => u.SecurityStamp, u => u.SecurityStamp + 1), ct);
    }

    private static string NewPassword()
    {
        const string chars = "abcdefghjkmnpqrstuvwxyz23456789";
        var core = string.Create(6, 0, (span, _) => { for (var i = 0; i < span.Length; i++) span[i] = chars[System.Security.Cryptography.RandomNumberGenerator.GetInt32(chars.Length)]; });
        return $"Cd{core}{System.Security.Cryptography.RandomNumberGenerator.GetInt32(10, 99)}";
    }

    // ---------- Xe ----------
    public async Task<PagedResult<VehicleView>> VehiclesAsync(string? search, VehicleType? type, VehicleStatus? status, Guid? apartmentId, int page, int pageSize = 30, CancellationToken ct = default)
    {
        me.Require(Permissions.ResidentView);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var q = db.Set<Vehicle>().AsNoTracking().Where(v => v.ProjectId == pid).InScope(db, me, v => v.ApartmentId);
        if (type is { } t) q = q.Where(v => v.Type == t);
        if (status is { } s) q = q.Where(v => v.Status == s);
        if (apartmentId is { } a) q = q.Where(v => v.ApartmentId == a);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var p = $"%{search.Trim().Replace(" ", "").Replace("-", "").Replace(".", "")}%";
            q = q.Where(v => EF.Functions.ILike(v.Plate.Replace("-", "").Replace(".", "").Replace(" ", ""), p) || (v.CardNo != null && EF.Functions.ILike(v.CardNo, p)) || EF.Functions.ILike(v.Apartment!.Code, p));
        }
        return await q.OrderBy(v => v.Apartment!.Code).ThenBy(v => v.Type)
            .Select(v => new VehicleView(v.Id, v.ApartmentId, v.Apartment!.Code, v.Type, v.Plate, v.Brand, v.Color, v.CardNo, v.Status, v.StartDate, v.EndDate, v.Note))
            .ToPagedAsync(page, pageSize, ct);
    }

    public async Task SaveVehicleAsync(Vehicle m, CancellationToken ct = default)
    {
        me.Require(Permissions.VehicleManage);
        var pid = me.RequireProject();
        var plate = (m.Plate ?? "").Trim().ToUpperInvariant();
        new Guard().Require(m.ApartmentId != Guid.Empty, "ApartmentId", "Chọn căn hộ.")
            .Require(m.Type == VehicleType.Bicycle || plate.Length >= 5, "Plate", "Nhập biển số xe.")
            .Require(m.EndDate is null || m.EndDate >= m.StartDate, "EndDate", "Ngày kết thúc phải sau ngày bắt đầu.").ThrowIfInvalid();
        await using var db = dbf.Create();
        if (!await db.Set<Apartment>().AnyAsync(a => a.Id == m.ApartmentId && a.ProjectId == pid, ct)) throw new ValidationException("Căn hộ không thuộc dự án.");
        await db.EnsureApartmentAsync(me, m.ApartmentId, ct);
        if (plate.Length > 0 && await db.Set<Vehicle>().AnyAsync(v => v.ProjectId == pid && v.Plate == plate && v.Status == VehicleStatus.Active && v.Id != m.Id, ct))
            throw new ValidationException($"Biển số {plate} đang được đăng ký.");
        var e = await db.Set<Vehicle>().FirstOrDefaultAsync(v => v.Id == m.Id && v.ProjectId == pid, ct);
        if (e is null) { e = new Vehicle { ProjectId = pid }; db.Set<Vehicle>().Add(e); }
        else await db.EnsureApartmentAsync(me, e.ApartmentId, ct);
        e.ApartmentId = m.ApartmentId; e.Type = m.Type; e.Plate = plate; e.Brand = TextUtil.Trim(m.Brand); e.Color = TextUtil.Trim(m.Color);
        e.CardNo = TextUtil.Trim(m.CardNo)?.ToUpperInvariant(); e.Status = m.Status; e.StartDate = m.StartDate == default ? clock.Today : m.StartDate;
        e.EndDate = m.Status == VehicleStatus.Cancelled ? m.EndDate ?? clock.Today : m.EndDate; e.Note = TextUtil.Trim(m.Note);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        { throw new ValidationException("Số thẻ xe đang được dùng cho xe khác."); }
    }

    // ---------- Cư dân dùng app ----------
    public async Task<List<MyApartment>> MyApartmentsAsync(CancellationToken ct = default)
    {
        var uid = me.RequireUserId();
        await using var db = dbf.Create();
        return await db.Set<ApartmentMember>().AsNoTracking().Where(m => m.Resident!.UserId == uid && m.MoveOutDate == null)
            .Select(m => new MyApartment(m.ApartmentId, m.Apartment!.Code, m.Apartment.ProjectId, db.Set<Project>().Where(p => p.Id == m.Apartment.ProjectId).Select(p => p.Name).First(),
                m.Apartment.Building!.Name, m.Apartment.Area, m.Role, m.IsHouseholder, db.Set<Project>().Where(p => p.Id == m.Apartment.ProjectId).Select(p => p.Hotline).First()))
            .ToListAsync(ct);
    }

    public async Task<(List<MemberView> Members, List<VehicleView> Vehicles)> MyHouseholdAsync(Guid apartmentId, CancellationToken ct = default)
    {
        var uid = me.RequireUserId();
        await using var db = dbf.Create();
        if (!await db.Set<ApartmentMember>().AnyAsync(m => m.ApartmentId == apartmentId && m.Resident!.UserId == uid && m.MoveOutDate == null, ct)) throw new ForbiddenException();
        var members = await Members(db, m => m.ApartmentId == apartmentId && m.MoveOutDate == null).ToListAsync(ct);
        var vehicles = await db.Set<Vehicle>().AsNoTracking().Where(v => v.ApartmentId == apartmentId && v.Status != VehicleStatus.Cancelled)
            .Select(v => new VehicleView(v.Id, v.ApartmentId, v.Apartment!.Code, v.Type, v.Plate, v.Brand, v.Color, v.CardNo, v.Status, v.StartDate, v.EndDate, null)).ToListAsync(ct);
        return (members, vehicles);
    }
}

/// <summary>Cư dân được truy cập căn hộ nào; danh sách tài khoản app để gửi thông báo.</summary>
internal sealed class ResidentAccess(IAppDbFactory dbf, ICurrentUser me) : IResidentAccess
{
    public async Task<IReadOnlyList<Guid>> MyApartmentIdsAsync(CancellationToken ct = default)
    {
        if (me.UserId is not { } uid) return [];
        await using var db = dbf.Create();
        return await db.Set<ApartmentMember>().Where(m => m.Resident!.UserId == uid && m.MoveOutDate == null).Select(m => m.ApartmentId).Distinct().ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> UserIdsOfApartmentsAsync(IEnumerable<Guid> apartmentIds, CancellationToken ct = default)
    {
        var ids = apartmentIds.Distinct().ToList();
        await using var db = dbf.Create();
        return await db.Set<ApartmentMember>().Where(m => ids.Contains(m.ApartmentId) && m.MoveOutDate == null && m.Resident!.UserId != null)
            .Select(m => m.Resident!.UserId!.Value).Distinct().ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> UserIdsOfProjectAsync(Guid projectId, IEnumerable<Guid>? buildingIds = null, CancellationToken ct = default)
    {
        var b = buildingIds?.ToList() ?? [];
        await using var db = dbf.Create();
        return await db.Set<ApartmentMember>().Where(m => m.Apartment!.ProjectId == projectId && m.MoveOutDate == null && m.Resident!.UserId != null
                && (b.Count == 0 || b.Contains(m.Apartment.BuildingId)))
            .Select(m => m.Resident!.UserId!.Value).Distinct().ToListAsync(ct);
    }
}

/// <summary>Phí gửi xe tháng: mỗi xe đang hoạt động trong kỳ = 1 tháng. Đơn giá lấy theo mã phí ở bảng giá (phân hệ Phí).</summary>
internal sealed class ParkingCharges : IBillableSource
{
    public async Task<IReadOnlyList<BillableCharge>> GetChargesAsync(IAppDb db, Guid projectId, int period, CancellationToken ct)
    {
        var start = Period.Start(period); var end = Period.End(period);
        var vehicles = await db.Set<Vehicle>().AsNoTracking()
            .Where(v => v.ProjectId == projectId && v.Status != VehicleStatus.Suspended && v.StartDate <= end && (v.EndDate == null || v.EndDate >= start))
            .Select(v => new { v.ApartmentId, v.Type, v.Plate, v.Id }).ToListAsync(ct);
        return vehicles.Select(v => new BillableCharge(v.ApartmentId, ResidentService.FeeCodeOf(v.Type),
            $"Gửi {ResidentService.VehicleName(v.Type).ToLowerInvariant()}{(string.IsNullOrEmpty(v.Plate) ? "" : " " + v.Plate)}", 1, 0, v.Id.ToString())).ToList();
    }
}

internal sealed class ResidentsDashboard(IAppDbFactory dbf, ICurrentUser me) : IDashboardContributor
{
    public async Task<IEnumerable<DashboardItem>> GetAsync(Guid projectId, CancellationToken ct)
    {
        await using var db = dbf.Create();
        var members = db.Set<ApartmentMember>().InScope(db, me, m => m.ApartmentId).Where(m => m.Apartment!.ProjectId == projectId && m.MoveOutDate == null);
        var residents = await members.CountAsync(ct);
        var noApp = await members.Where(m => m.IsHouseholder && m.Resident!.UserId == null && m.Resident.Phone != null).Select(m => m.ResidentId).Distinct().CountAsync(ct);
        var unregistered = await db.Set<ApartmentMember>().InScope(db, me, m => m.ApartmentId).CountAsync(m => m.Apartment!.ProjectId == projectId && m.MoveOutDate == null && !m.ResidenceRegistered, ct);
        return
        [
            new("residents", "Cư dân đang ở", residents, "/residents"),
            new("residents", "Chủ hộ chưa có tài khoản app", noApp, "/residents", noApp > 0 ? "warning" : "info"),
            new("residents", "Nhân khẩu chưa đăng ký tạm trú", unregistered, "/residents", unregistered > 0 ? "warning" : "info"),
        ];
    }
}

public static class ResidentsModule
{
    public static IServiceCollection AddResidentsModule(this IServiceCollection s)
    {
        s.AddScoped<ResidentService>();
        s.AddScoped<IResidentAccess, ResidentAccess>();
        s.AddScoped<IBillableSource, ParkingCharges>();
        s.AddScoped<IDashboardContributor, ResidentsDashboard>();
        return s;
    }
}
