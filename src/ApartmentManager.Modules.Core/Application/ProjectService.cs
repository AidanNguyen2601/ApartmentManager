using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace ApartmentManager.Modules.Core.Application;

public sealed record ProjectItem(Guid Id, string Code, string Name, string? Address, string? Hotline, int Buildings, int Apartments, int Occupied, bool IsActive);
public sealed record BuildingItem(Guid Id, string Code, string Name, int Floors, int SortOrder, int Apartments);
public sealed record ApartmentItem(Guid Id, string Code, Guid BuildingId, string BuildingName, int Floor, decimal Area, ApartmentType Type, ApartmentStatus Status, DateOnly? HandoverDate, string? Note);

/// <summary>Dự án, toà nhà, căn hộ.</summary>
public sealed class ProjectService(IAppDbFactory dbf, ICurrentUser me)
{
    public static string TypeName(ApartmentType t) => t switch
    {
        ApartmentType.Apartment => "Căn hộ", ApartmentType.Duplex => "Duplex", ApartmentType.Penthouse => "Penthouse",
        ApartmentType.Shophouse => "Shophouse", _ => "Văn phòng"
    };

    public static string StatusName(ApartmentStatus s) => s switch
    {
        ApartmentStatus.Vacant => "Trống", ApartmentStatus.Occupied => "Chủ ở", ApartmentStatus.Rented => "Cho thuê", _ => "Đang sửa chữa"
    };

    // ---------- Dự án ----------
    /// <summary>Các dự án người dùng được làm việc.</summary>
    public async Task<List<ProjectItem>> MyProjectsAsync(bool includeInactive = false, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        var q = db.Set<Project>().AsNoTracking().Where(p => includeInactive || p.IsActive);
        if (!me.HasPermission(Permissions.ProjectAll))
        {
            var uid = me.RequireUserId();
            q = q.Where(p => db.Set<UserProject>().Any(u => u.UserId == uid && u.ProjectId == p.Id));
        }
        return await q.OrderBy(p => p.Name).Select(p => new ProjectItem(p.Id, p.Code, p.Name, p.Address, p.Hotline,
            db.Set<Building>().Count(b => b.ProjectId == p.Id), db.Set<Apartment>().Count(a => a.ProjectId == p.Id),
            db.Set<Apartment>().Count(a => a.ProjectId == p.Id && (a.Status == ApartmentStatus.Occupied || a.Status == ApartmentStatus.Rented)), p.IsActive)).ToListAsync(ct);
    }

    public async Task<Project> GetProjectAsync(Guid id, CancellationToken ct = default)
    {
        if (!me.CanAccessProject(id)) throw new ForbiddenException();
        await using var db = dbf.Create();
        return await db.Set<Project>().AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("dự án");
    }

    public async Task<Guid> SaveProjectAsync(Project m, CancellationToken ct = default)
    {
        me.Require(Permissions.ProjectManage);
        var isNew = m.Id == Guid.Empty || !(await ExistsAsync(m.Id, ct));
        if (isNew) me.Require(Permissions.ProjectAll); // tạo dự án mới: cấp công ty
        else if (!me.CanAccessProject(m.Id)) throw new ForbiddenException();
        new Guard().NotEmpty(m.Code, "Code", "Mã dự án").NotEmpty(m.Name, "Name", "Tên dự án")
            .Require(m.BankBin is null || System.Text.RegularExpressions.Regex.IsMatch(m.BankBin.Trim(), @"^\d{6}$"), "BankBin", "Mã BIN ngân hàng gồm 6 chữ số.")
            .Require(m.BankAccountNo is null || System.Text.RegularExpressions.Regex.IsMatch(m.BankAccountNo.Trim(), @"^[0-9A-Za-z]{4,19}$"), "BankAccountNo", "Số tài khoản không hợp lệ.")
            .ThrowIfInvalid();
        await using var db = dbf.Create();
        if (await db.Set<Project>().AnyAsync(p => p.Code == m.Code.Trim() && p.Id != m.Id, ct)) throw new ValidationException("Mã dự án đã tồn tại.");
        var e = await db.Set<Project>().FirstOrDefaultAsync(p => p.Id == m.Id, ct);
        if (e is null) { e = new Project(); if (m.Id != Guid.Empty) e.Id = m.Id; db.Set<Project>().Add(e); }
        e.Code = m.Code.Trim().ToUpperInvariant(); e.Name = m.Name.Trim(); e.Address = TextUtil.Trim(m.Address); e.Investor = TextUtil.Trim(m.Investor);
        e.Hotline = TextUtil.Trim(m.Hotline); e.Email = TextUtil.Trim(m.Email); e.BankBin = TextUtil.Trim(m.BankBin); e.BankName = TextUtil.Trim(m.BankName);
        e.BankAccountNo = TextUtil.Trim(m.BankAccountNo); e.BankAccountName = TextUtil.Trim(m.BankAccountName)?.ToUpperInvariant(); e.IsActive = m.IsActive;
        await db.SaveChangesAsync(ct);
        return e.Id;
    }

    private async Task<bool> ExistsAsync(Guid id, CancellationToken ct)
    {
        await using var db = dbf.Create();
        return await db.Set<Project>().AnyAsync(p => p.Id == id, ct);
    }

    // ---------- Toà nhà ----------
    public async Task<List<BuildingItem>> BuildingsAsync(CancellationToken ct = default)
    {
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        return await db.Set<Building>().AsNoTracking().Where(b => b.ProjectId == pid).InBuildings(me).OrderBy(b => b.SortOrder).ThenBy(b => b.Code)
            .Select(b => new BuildingItem(b.Id, b.Code, b.Name, b.Floors, b.SortOrder, db.Set<Apartment>().Count(a => a.BuildingId == b.Id))).ToListAsync(ct);
    }

    public async Task SaveBuildingAsync(Building m, CancellationToken ct = default)
    {
        me.Require(Permissions.ProjectManage);
        var pid = me.RequireProject();
        new Guard().NotEmpty(m.Code, "Code", "Mã toà").NotEmpty(m.Name, "Name", "Tên toà").Require(m.Floors is > 0 and <= 120, "Floors", "Số tầng 1–120.").ThrowIfInvalid();
        await using var db = dbf.Create();
        if (await db.Set<Building>().AnyAsync(b => b.ProjectId == pid && b.Code == m.Code.Trim() && b.Id != m.Id, ct)) throw new ValidationException("Mã toà đã tồn tại.");
        var e = await db.Set<Building>().FirstOrDefaultAsync(b => b.Id == m.Id && b.ProjectId == pid, ct);
        if (e is null) { e = new Building { ProjectId = pid }; db.Set<Building>().Add(e); }
        e.Code = m.Code.Trim().ToUpperInvariant(); e.Name = m.Name.Trim(); e.Floors = m.Floors; e.SortOrder = m.SortOrder;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Sinh nhanh căn hộ cho toà: tầng [from..to] × số căn mỗi tầng. Mã: {toà}-{tầng}.{số} (VD A-12.05). Bỏ qua căn đã có.</summary>
    public async Task<int> GenerateApartmentsAsync(Guid buildingId, int fromFloor, int toFloor, int unitsPerFloor, decimal defaultArea, CancellationToken ct = default)
    {
        me.Require(Permissions.ProjectManage);
        var pid = me.RequireProject();
        new Guard().Require(fromFloor >= 1 && toFloor >= fromFloor, "Floor", "Khoảng tầng không hợp lệ.")
            .Require(unitsPerFloor is > 0 and <= 50, "Units", "Số căn mỗi tầng 1–50.").Require(defaultArea > 0, "Area", "Diện tích phải lớn hơn 0.").ThrowIfInvalid();
        await using var db = dbf.Create();
        me.EnsureBuilding(buildingId);
        var b = await db.Set<Building>().FirstOrDefaultAsync(x => x.Id == buildingId && x.ProjectId == pid, ct) ?? throw new NotFoundException("toà nhà");
        if (toFloor > b.Floors) throw new ValidationException($"Toà {b.Code} chỉ có {b.Floors} tầng.");
        var existing = (await db.Set<Apartment>().Where(a => a.ProjectId == pid).Select(a => a.Code).ToListAsync(ct)).ToHashSet();
        var added = 0;
        for (var f = fromFloor; f <= toFloor; f++)
            for (var u = 1; u <= unitsPerFloor; u++)
            {
                var code = $"{b.Code}-{f:00}.{u:00}";
                if (!existing.Add(code)) continue;
                db.Set<Apartment>().Add(new Apartment { ProjectId = pid, BuildingId = b.Id, Code = code, Floor = f, Area = defaultArea, Status = ApartmentStatus.Vacant });
                added++;
            }
        await db.SaveChangesAsync(ct);
        return added;
    }

    // ---------- Căn hộ ----------
    public async Task<PagedResult<ApartmentItem>> ApartmentsAsync(Guid? buildingId, ApartmentStatus? status, string? search, int page, int pageSize = 30, CancellationToken ct = default)
    {
        if (!me.HasPermission(Permissions.ResidentView) && !me.HasPermission(Permissions.ProjectManage)) throw new ForbiddenException();
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var q = db.Set<Apartment>().AsNoTracking().Where(a => a.ProjectId == pid).InBuildings(me);
        if (buildingId is { } b) q = q.Where(a => a.BuildingId == b);
        if (status is { } s) q = q.Where(a => a.Status == s);
        if (!string.IsNullOrWhiteSpace(search)) q = q.Where(a => EF.Functions.ILike(a.Code, $"%{search.Trim()}%"));
        return await q.OrderBy(a => a.Building!.SortOrder).ThenBy(a => a.Code)
            .Select(a => new ApartmentItem(a.Id, a.Code, a.BuildingId, a.Building!.Name, a.Floor, a.Area, a.Type, a.Status, a.HandoverDate, a.Note))
            .ToPagedAsync(page, pageSize, ct);
    }

    public async Task<List<ApartmentItem>> ApartmentOptionsAsync(CancellationToken ct = default)
    {
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        return await db.Set<Apartment>().AsNoTracking().Where(a => a.ProjectId == pid).InBuildings(me).OrderBy(a => a.Code)
            .Select(a => new ApartmentItem(a.Id, a.Code, a.BuildingId, a.Building!.Name, a.Floor, a.Area, a.Type, a.Status, a.HandoverDate, null)).ToListAsync(ct);
    }

    /// <summary>Căn hộ thuộc dự án đang làm việc (dùng chung cho các phân hệ để kiểm tra quyền).</summary>
    public async Task<Apartment> GetApartmentAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        var a = await db.Set<Apartment>().AsNoTracking().Include(x => x.Building).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("căn hộ");
        if (!me.IsResident && !me.CanAccessProject(a.ProjectId)) throw new ForbiddenException();
        if (!me.IsResident && !new[] { Permissions.ResidentView, Permissions.ProjectManage, Permissions.BillingView }.Any(me.HasPermission)) throw new ForbiddenException();
        if (!me.IsResident && a.ProjectId == me.ProjectId) me.EnsureBuilding(a.BuildingId);
        return a;
    }

    public async Task SaveApartmentAsync(Apartment m, CancellationToken ct = default)
    {
        me.Require(Permissions.ProjectManage);
        var pid = me.RequireProject();
        new Guard().NotEmpty(m.Code, "Code", "Mã căn").Require(m.Area > 0, "Area", "Diện tích phải lớn hơn 0.").Require(m.BuildingId != Guid.Empty, "BuildingId", "Chọn toà.").ThrowIfInvalid();
        await using var db = dbf.Create();
        if (!await db.Set<Building>().AnyAsync(b => b.Id == m.BuildingId && b.ProjectId == pid, ct)) throw new ValidationException("Toà không thuộc dự án.");
        me.EnsureBuilding(m.BuildingId);
        if (await db.Set<Apartment>().AnyAsync(a => a.ProjectId == pid && a.Code == m.Code.Trim() && a.Id != m.Id, ct)) throw new ValidationException("Mã căn đã tồn tại.");
        var e = await db.Set<Apartment>().FirstOrDefaultAsync(a => a.Id == m.Id && a.ProjectId == pid, ct);
        if (e is null) { e = new Apartment { ProjectId = pid }; db.Set<Apartment>().Add(e); }
        else me.EnsureBuilding(e.BuildingId);
        e.Code = m.Code.Trim().ToUpperInvariant(); e.BuildingId = m.BuildingId; e.Floor = m.Floor; e.Area = m.Area; e.Type = m.Type; e.Status = m.Status;
        e.HandoverDate = m.HandoverDate; e.Note = TextUtil.Trim(m.Note);
        await db.SaveChangesAsync(ct);
    }

    public sealed record Occupancy(int Total, int Occupied, int Rented, int Vacant, decimal TotalArea);

    public async Task<Occupancy> OccupancyAsync(CancellationToken ct = default)
    {
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var g = await db.Set<Apartment>().Where(a => a.ProjectId == pid).InBuildings(me).GroupBy(a => a.Status).Select(x => new { x.Key, C = x.Count(), A = x.Sum(a => a.Area) }).ToListAsync(ct);
        int C(ApartmentStatus s) => g.FirstOrDefault(x => x.Key == s)?.C ?? 0;
        return new Occupancy(g.Sum(x => x.C), C(ApartmentStatus.Occupied), C(ApartmentStatus.Rented), C(ApartmentStatus.Vacant) + C(ApartmentStatus.Renovating), g.Sum(x => x.A));
    }
}
