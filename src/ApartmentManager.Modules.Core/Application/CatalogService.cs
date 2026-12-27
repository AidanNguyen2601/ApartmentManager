using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace ApartmentManager.Modules.Core.Application;

public sealed record DepartmentNode(Guid Id, string Code, string Name, Guid? ParentId, Guid? HeadUserId, string? HeadName,
    string? Phone, int SortOrder, bool IsActive, int Level, int MemberCount);

/// <summary>Danh mục: bộ phận BQL, chức vụ, danh mục dùng chung, nhà cung cấp / nhà thầu.</summary>
public sealed class CatalogService(IAppDbFactory dbf, ICurrentUser me)
{
    public static string CategoryName(CatalogCategory c) => c switch
    {
        CatalogCategory.TicketCategory => "Loại phản ánh",
        CatalogCategory.NoticeCategory => "Loại thông báo",
        CatalogCategory.AssetCategory => "Nhóm thiết bị",
        CatalogCategory.VisitPurpose => "Mục đích khách đến",
        CatalogCategory.Relation => "Quan hệ với chủ hộ",
        _ => c.ToString()
    };

    // ---------- Phòng ban (cây) ----------
    public async Task<List<DepartmentNode>> DepartmentTreeAsync(bool activeOnly = false, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        var all = await db.Set<Department>().AsNoTracking().Where(d => !activeOnly || d.IsActive).ToListAsync(ct);
        var counts = await db.Set<AppUser>().Where(u => u.IsActive && u.DepartmentId != null)
            .GroupBy(u => u.DepartmentId!.Value).Select(g => new { g.Key, C = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.C, ct);
        var heads = await db.Set<AppUser>().Where(u => all.Select(d => d.HeadUserId).Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        var result = new List<DepartmentNode>();
        void Walk(Guid? parent, int level)
        {
            foreach (var d in all.Where(x => x.ParentId == parent).OrderBy(x => x.SortOrder).ThenBy(x => x.Name))
            {
                result.Add(new DepartmentNode(d.Id, d.Code, d.Name, d.ParentId, d.HeadUserId,
                    d.HeadUserId is { } h ? heads.GetValueOrDefault(h) : null, d.Phone, d.SortOrder, d.IsActive, level, counts.GetValueOrDefault(d.Id)));
                Walk(d.Id, level + 1);
            }
        }
        Walk(null, 0);
        // phòng ban có cha không còn tồn tại / đã lọc: đưa ra cấp gốc
        foreach (var d in all.Where(x => result.All(r => r.Id != x.Id)))
            result.Add(new DepartmentNode(d.Id, d.Code, d.Name, d.ParentId, d.HeadUserId, null, d.Phone, d.SortOrder, d.IsActive, 0, counts.GetValueOrDefault(d.Id)));
        return result;
    }

    public async Task SaveDepartmentAsync(Department m, CancellationToken ct = default)
    {
        me.Require(Permissions.ProjectManage);
        new Guard().NotEmpty(m.Code, "Code", "Mã").NotEmpty(m.Name, "Name", "Tên").ThrowIfInvalid();
        await using var db = dbf.Create();
        if (await db.Set<Department>().AnyAsync(x => x.Code == m.Code.Trim() && x.Id != m.Id, ct)) throw new ValidationException("Mã phòng ban đã tồn tại.");
        if (m.ParentId == m.Id) throw new ValidationException("Phòng ban cha không hợp lệ.");
        var e = await db.Set<Department>().FirstOrDefaultAsync(x => x.Id == m.Id, ct);
        if (e is null) { e = new Department { Id = m.Id }; db.Set<Department>().Add(e); }
        else if (m.ParentId is { } p && await IsDescendantAsync(db, p, e.Id, ct)) throw new ValidationException("Không thể chọn phòng ban con làm phòng ban cha.");
        e.Code = m.Code.Trim(); e.Name = m.Name.Trim(); e.ParentId = m.ParentId; e.HeadUserId = m.HeadUserId;
        e.Phone = TextUtil.Trim(m.Phone); e.SortOrder = m.SortOrder; e.IsActive = m.IsActive;
        await db.SaveChangesAsync(ct);
    }

    private static async Task<bool> IsDescendantAsync(IAppDb db, Guid candidate, Guid ancestor, CancellationToken ct)
    {
        var map = await db.Set<Department>().ToDictionaryAsync(x => x.Id, x => x.ParentId, ct);
        Guid? cur = candidate;
        for (var i = 0; cur is { } c && i < 100; i++)
        {
            if (c == ancestor) return true;
            cur = map.GetValueOrDefault(c);
        }
        return false;
    }

    // ---------- Chức vụ ----------
    public async Task<List<Position>> PositionsAsync(CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        return await db.Set<Position>().AsNoTracking().OrderBy(x => x.Level).ThenBy(x => x.Name).ToListAsync(ct);
    }

    public async Task SavePositionAsync(Position m, CancellationToken ct = default)
    {
        me.Require(Permissions.ProjectManage);
        new Guard().NotEmpty(m.Code, "Code", "Mã").NotEmpty(m.Name, "Name", "Tên").ThrowIfInvalid();
        await using var db = dbf.Create();
        if (await db.Set<Position>().AnyAsync(x => x.Code == m.Code.Trim() && x.Id != m.Id, ct)) throw new ValidationException("Mã chức vụ đã tồn tại.");
        var e = await db.Set<Position>().FirstOrDefaultAsync(x => x.Id == m.Id, ct);
        if (e is null) { e = new Position { Id = m.Id }; db.Set<Position>().Add(e); }
        e.Code = m.Code.Trim(); e.Name = m.Name.Trim(); e.Level = m.Level; e.IsActive = m.IsActive;
        await db.SaveChangesAsync(ct);
    }

    // ---------- Danh mục dùng chung ----------
    public async Task<List<CatalogItem>> ItemsAsync(CatalogCategory category, bool activeOnly = false, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        return await db.Set<CatalogItem>().AsNoTracking().Where(x => x.Category == category && (!activeOnly || x.IsActive))
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Name).ToListAsync(ct);
    }

    public async Task SaveItemAsync(CatalogItem m, CancellationToken ct = default)
    {
        me.Require(Permissions.ProjectManage);
        new Guard().NotEmpty(m.Code, "Code", "Mã").NotEmpty(m.Name, "Name", "Tên").ThrowIfInvalid();
        await using var db = dbf.Create();
        if (await db.Set<CatalogItem>().AnyAsync(x => x.Category == m.Category && x.Code == m.Code.Trim() && x.Id != m.Id, ct))
            throw new ValidationException("Mã đã tồn tại trong danh mục.");
        var e = await db.Set<CatalogItem>().FirstOrDefaultAsync(x => x.Id == m.Id, ct);
        if (e is null) { e = new CatalogItem { Id = m.Id, Category = m.Category }; db.Set<CatalogItem>().Add(e); }
        e.Code = m.Code.Trim(); e.Name = m.Name.Trim(); e.Description = TextUtil.Trim(m.Description);
        e.SortOrder = m.SortOrder; e.IsActive = m.IsActive;
        await db.SaveChangesAsync(ct);
    }

    // ---------- Đối tác ----------
    public async Task<PagedResult<Partner>> PartnersAsync(string? search, int page, int pageSize = 20, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        var q = db.Set<Partner>().AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var p = $"%{TextUtil.Normalize(search)}%";
            q = q.Where(x => EF.Functions.ILike(EF.Functions.Unaccent(x.Name), p) || EF.Functions.ILike(x.Code, p) || (x.TaxCode != null && EF.Functions.ILike(x.TaxCode, p)));
        }
        return await q.OrderBy(x => x.Name).ToPagedAsync(page, pageSize, ct);
    }

    public async Task<List<Partner>> PartnerOptionsAsync(CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        return await db.Set<Partner>().AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync(ct);
    }

    public async Task SavePartnerAsync(Partner m, CancellationToken ct = default)
    {
        me.Require(Permissions.ProjectManage);
        new Guard().NotEmpty(m.Code, "Code", "Mã").NotEmpty(m.Name, "Name", "Tên đối tác")
            .Require(m.TaxCode is null || System.Text.RegularExpressions.Regex.IsMatch(m.TaxCode.Trim(), @"^\d{10}(-\d{3})?$"), "TaxCode", "Mã số thuế gồm 10 số (hoặc 10 số-3 số).")
            .ThrowIfInvalid();
        await using var db = dbf.Create();
        if (await db.Set<Partner>().AnyAsync(x => x.Code == m.Code.Trim() && x.Id != m.Id, ct)) throw new ValidationException("Mã đối tác đã tồn tại.");
        var e = await db.Set<Partner>().FirstOrDefaultAsync(x => x.Id == m.Id, ct);
        if (e is null) { e = new Partner { Id = m.Id }; db.Set<Partner>().Add(e); }
        e.Code = m.Code.Trim(); e.Name = m.Name.Trim(); e.Kind = m.Kind; e.TaxCode = TextUtil.Trim(m.TaxCode);
        e.Address = TextUtil.Trim(m.Address); e.Phone = TextUtil.Trim(m.Phone); e.Email = TextUtil.Trim(m.Email);
        e.Representative = TextUtil.Trim(m.Representative); e.BankAccount = TextUtil.Trim(m.BankAccount); e.IsActive = m.IsActive;
        await db.SaveChangesAsync(ct);
    }

    // ---------- Xoá chung ----------
    public async Task DeleteAsync<T>(Guid id, CancellationToken ct = default) where T : Entity
    {
        me.Require(Permissions.ProjectManage);
        await using var db = dbf.Create();
        var e = await db.Set<T>().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("bản ghi");
        db.Set<T>().Remove(e);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            throw new AppException("Bản ghi đang được sử dụng nên không xoá được. Hãy chuyển sang trạng thái ngừng sử dụng.");
        }
    }
}
