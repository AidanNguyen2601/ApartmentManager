using ApartmentManager.Modules.Core.Application;
using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApartmentManager.Modules.Operations;

public enum AssetStatus { Operating = 0, UnderMaintenance = 1, Broken = 2, Retired = 3 }

/// <summary>Thiết bị / hệ thống kỹ thuật của toà: thang máy, máy phát, bơm, PCCC, camera...</summary>
public class Asset : Entity
{
    public Guid ProjectId { get; set; }
    public Guid? BuildingId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public Guid? CategoryId { get; set; }          // CatalogCategory.AssetCategory
    public string? Location { get; set; }
    public string? Manufacturer { get; set; }
    public string? Model { get; set; }
    public string? SerialNo { get; set; }
    public DateOnly? InstalledOn { get; set; }
    public DateOnly? WarrantyUntil { get; set; }
    public Guid? VendorId { get; set; }            // đối tác bảo trì (Partner)
    public AssetStatus Status { get; set; }
    public string? Note { get; set; }
}

/// <summary>Kế hoạch bảo trì định kỳ của một thiết bị.</summary>
public class MaintenancePlan : Entity
{
    public Guid AssetId { get; set; }
    public Asset? Asset { get; set; }
    public string Title { get; set; } = "";
    public int IntervalDays { get; set; } = 30;
    public DateOnly NextDueOn { get; set; }
    public string? Checklist { get; set; }         // mỗi dòng một hạng mục
    public bool IsActive { get; set; } = true;
}

public class MaintenanceLog : Entity
{
    public Guid AssetId { get; set; }
    public Asset? Asset { get; set; }
    public Guid? PlanId { get; set; }
    public DateOnly PerformedOn { get; set; }
    public string Kind { get; set; } = "Định kỳ";  // Định kỳ / Sửa chữa / Kiểm định
    public string Content { get; set; } = "";
    public string? PerformedBy { get; set; }
    public decimal Cost { get; set; }
    public string? Result { get; set; }
    public Guid? TicketId { get; set; }            // sửa chữa phát sinh từ phản ánh
}

public static class OperationsModel
{
    public static void Configure(ModelBuilder mb)
    {
        mb.Entity<Asset>(e =>
        {
            e.ToTable("assets", "ops");
            e.HasIndex(x => new { x.ProjectId, x.Code }).IsUnique();
            e.Property(x => x.Code).HasMaxLength(50);
            e.Property(x => x.Name).HasMaxLength(200);
            e.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Building>().WithMany().HasForeignKey(x => x.BuildingId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<CatalogItem>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<Partner>().WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.SetNull);
        });
        mb.Entity<MaintenancePlan>(e =>
        {
            e.ToTable("maintenance_plans", "ops");
            e.HasIndex(x => x.NextDueOn);
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<MaintenanceLog>(e =>
        {
            e.ToTable("maintenance_logs", "ops");
            e.HasIndex(x => new { x.AssetId, x.PerformedOn });
            e.Property(x => x.Cost).HasPrecision(14, 0);
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<MaintenancePlan>().WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.SetNull);
        });
    }
}

public sealed record AssetListItem(Guid Id, string Code, string Name, string? Category, string? Building, string? Location, AssetStatus Status,
    DateOnly? WarrantyUntil, DateOnly? NextDueOn, DateOnly? LastMaintenance);
public sealed record PlanView(Guid Id, Guid AssetId, string AssetCode, string AssetName, string Title, int IntervalDays, DateOnly NextDueOn, string? Checklist, bool IsActive, bool Overdue, bool DueSoon);
public sealed record LogView(Guid Id, Guid AssetId, string AssetCode, string AssetName, DateOnly PerformedOn, string Kind, string Content, string? PerformedBy, decimal Cost, string? Result);

public sealed class OperationsService(IAppDbFactory dbf, ICurrentUser me, IClock clock)
{
    public static string StatusName(AssetStatus s) => s switch
    {
        AssetStatus.Operating => "Đang hoạt động", AssetStatus.UnderMaintenance => "Đang bảo trì", AssetStatus.Broken => "Hỏng", _ => "Ngừng sử dụng"
    };

    public async Task<PagedResult<AssetListItem>> AssetsAsync(string? search, Guid? buildingId, Guid? categoryId, AssetStatus? status, int page, int pageSize = 30, CancellationToken ct = default)
    {
        me.Require(Permissions.OpsManage);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var q = db.Set<Asset>().AsNoTracking().Where(a => a.ProjectId == pid);
        if (me.Buildings() is { } scope) q = q.Where(a => a.BuildingId == null || scope.Contains(a.BuildingId.Value));
        if (buildingId is { } b) q = q.Where(a => a.BuildingId == b);
        if (categoryId is { } c) q = q.Where(a => a.CategoryId == c);
        if (status is { } s) q = q.Where(a => a.Status == s);
        if (!string.IsNullOrWhiteSpace(search)) { var p = $"%{TextUtil.Normalize(search)}%"; q = q.Where(a => EF.Functions.ILike(a.Code, p) || EF.Functions.ILike(EF.Functions.Unaccent(a.Name), p)); }
        return await q.OrderBy(a => a.Code).Select(a => new AssetListItem(a.Id, a.Code, a.Name,
            db.Set<CatalogItem>().Where(x => x.Id == a.CategoryId).Select(x => x.Name).FirstOrDefault(),
            db.Set<Building>().Where(x => x.Id == a.BuildingId).Select(x => x.Name).FirstOrDefault(), a.Location, a.Status, a.WarrantyUntil,
            db.Set<MaintenancePlan>().Where(p => p.AssetId == a.Id && p.IsActive).Min(p => (DateOnly?)p.NextDueOn),
            db.Set<MaintenanceLog>().Where(l => l.AssetId == a.Id).Max(l => (DateOnly?)l.PerformedOn))).ToPagedAsync(page, pageSize, ct);
    }

    public async Task<Asset> GetAssetAsync(Guid id, CancellationToken ct = default)
    {
        me.Require(Permissions.OpsManage);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var asset = await db.Set<Asset>().AsNoTracking().FirstOrDefaultAsync(a => a.Id == id && a.ProjectId == pid, ct) ?? throw new NotFoundException("thiết bị");
        me.EnsureBuilding(asset.BuildingId);
        return asset;
    }

    public async Task<Guid> SaveAssetAsync(Asset m, CancellationToken ct = default)
    {
        me.Require(Permissions.OpsManage);
        var pid = me.RequireProject();
        new Guard().NotEmpty(m.Code, "Code", "Mã thiết bị").NotEmpty(m.Name, "Name", "Tên thiết bị").ThrowIfInvalid();
        await using var db = dbf.Create();
        var code = m.Code.Trim().ToUpperInvariant();
        if (await db.Set<Asset>().AnyAsync(a => a.ProjectId == pid && a.Code == code && a.Id != m.Id, ct)) throw new ValidationException($"Mã {code} đã tồn tại.");
        if (m.BuildingId is { } b && !await db.Set<Building>().AnyAsync(x => x.Id == b && x.ProjectId == pid, ct)) throw new ValidationException("Toà nhà không thuộc dự án.");
        var e = await db.Set<Asset>().FirstOrDefaultAsync(a => a.Id == m.Id && a.ProjectId == pid, ct);
        me.EnsureBuilding(m.BuildingId);
        if (e is null) { e = new Asset { ProjectId = pid }; db.Set<Asset>().Add(e); }
        else me.EnsureBuilding(e.BuildingId);
        e.Code = code; e.Name = m.Name.Trim(); e.BuildingId = m.BuildingId; e.CategoryId = m.CategoryId; e.Location = TextUtil.Trim(m.Location);
        e.Manufacturer = TextUtil.Trim(m.Manufacturer); e.Model = TextUtil.Trim(m.Model); e.SerialNo = TextUtil.Trim(m.SerialNo); e.InstalledOn = m.InstalledOn;
        e.WarrantyUntil = m.WarrantyUntil; e.VendorId = m.VendorId; e.Status = m.Status; e.Note = TextUtil.Trim(m.Note);
        await db.SaveChangesAsync(ct);
        return e.Id;
    }

    public async Task<List<PlanView>> PlansAsync(Guid? assetId, bool dueOnly, CancellationToken ct = default)
    {
        me.Require(Permissions.OpsManage);
        var pid = me.RequireProject();
        var today = clock.Today; var soon = today.AddDays(7);
        await using var db = dbf.Create();
        var q = db.Set<MaintenancePlan>().AsNoTracking().Where(p => p.Asset!.ProjectId == pid);
        if (me.Buildings() is { } scope) q = q.Where(p => p.Asset!.BuildingId == null || scope.Contains(p.Asset.BuildingId.Value));
        if (assetId is { } a) q = q.Where(p => p.AssetId == a);
        if (dueOnly) q = q.Where(p => p.IsActive && p.NextDueOn <= soon);
        return await q.OrderBy(p => !p.IsActive).ThenBy(p => p.NextDueOn)
            .Select(p => new PlanView(p.Id, p.AssetId, p.Asset!.Code, p.Asset.Name, p.Title, p.IntervalDays, p.NextDueOn, p.Checklist, p.IsActive,
                p.IsActive && p.NextDueOn < today, p.IsActive && p.NextDueOn >= today && p.NextDueOn <= soon)).ToListAsync(ct);
    }

    public async Task SavePlanAsync(Guid? id, Guid assetId, string title, int intervalDays, DateOnly nextDueOn, string? checklist, bool isActive, CancellationToken ct = default)
    {
        me.Require(Permissions.OpsManage);
        var pid = me.RequireProject();
        new Guard().NotEmpty(title, "Title", "Tên công việc").Require(intervalDays is >= 1 and <= 3650, "IntervalDays", "Chu kỳ 1–3650 ngày.").ThrowIfInvalid();
        await using var db = dbf.Create();
        if (!await db.Set<Asset>().AnyAsync(a => a.Id == assetId && a.ProjectId == pid, ct)) throw new NotFoundException("thiết bị");
        var p = id is { } x ? await db.Set<MaintenancePlan>().FirstOrDefaultAsync(m => m.Id == x && m.AssetId == assetId, ct) : null;
        if (p is null) { p = new MaintenancePlan { AssetId = assetId }; db.Set<MaintenancePlan>().Add(p); }
        p.Title = title.Trim(); p.IntervalDays = intervalDays; p.NextDueOn = nextDueOn; p.Checklist = TextUtil.Trim(checklist); p.IsActive = isActive;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Ghi nhật ký bảo trì; nếu theo kế hoạch thì dời hạn kế tiếp = ngày thực hiện + chu kỳ.</summary>
    public async Task LogAsync(Guid assetId, Guid? planId, DateOnly performedOn, string kind, string content, string? performedBy, decimal cost, string? result,
        AssetStatus? newStatus, CancellationToken ct = default)
    {
        me.Require(Permissions.OpsManage);
        var pid = me.RequireProject();
        new Guard().NotEmpty(content, "Content", "Nội dung").Require(performedOn <= clock.Today, "PerformedOn", "Ngày thực hiện không được sau hôm nay.")
            .Require(cost >= 0, "Cost", "Chi phí không được âm.").ThrowIfInvalid();
        await using var db = dbf.Create();
        var asset = await db.Set<Asset>().FirstOrDefaultAsync(a => a.Id == assetId && a.ProjectId == pid, ct) ?? throw new NotFoundException("thiết bị");
        db.Set<MaintenanceLog>().Add(new MaintenanceLog
        {
            AssetId = assetId, PlanId = planId, PerformedOn = performedOn, Kind = string.IsNullOrWhiteSpace(kind) ? "Định kỳ" : kind.Trim(), Content = content.Trim(),
            PerformedBy = TextUtil.Trim(performedBy), Cost = cost, Result = TextUtil.Trim(result)
        });
        if (planId is { } p)
        {
            var plan = await db.Set<MaintenancePlan>().FirstOrDefaultAsync(x => x.Id == p && x.AssetId == assetId, ct) ?? throw new NotFoundException("kế hoạch");
            var next = performedOn.AddDays(plan.IntervalDays);
            if (next > plan.NextDueOn) plan.NextDueOn = next;
        }
        if (newStatus is { } s) asset.Status = s;
        await db.SaveChangesAsync(ct);
    }

    public async Task<PagedResult<LogView>> LogsAsync(Guid? assetId, DateOnly? from, DateOnly? to, int page, int pageSize = 30, CancellationToken ct = default)
    {
        me.Require(Permissions.OpsManage);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var q = db.Set<MaintenanceLog>().AsNoTracking().Where(l => l.Asset!.ProjectId == pid);
        if (me.Buildings() is { } scope) q = q.Where(l => l.Asset!.BuildingId == null || scope.Contains(l.Asset.BuildingId.Value));
        if (assetId is { } a) q = q.Where(l => l.AssetId == a);
        if (from is { } f) q = q.Where(l => l.PerformedOn >= f);
        if (to is { } t) q = q.Where(l => l.PerformedOn <= t);
        return await q.OrderByDescending(l => l.PerformedOn).ThenByDescending(l => l.CreatedAt)
            .Select(l => new LogView(l.Id, l.AssetId, l.Asset!.Code, l.Asset.Name, l.PerformedOn, l.Kind, l.Content, l.PerformedBy, l.Cost, l.Result))
            .ToPagedAsync(page, pageSize, ct);
    }
}

/// <summary>Nhắc kỹ thuật các hạng mục bảo trì đến hạn trong 3 ngày hoặc quá hạn (mỗi kế hoạch mỗi ngày một lần).</summary>
internal sealed class MaintenanceDueJob(IAppDbFactory dbf, IClock clock, INotificationService notify, IDirectory directory) : IScheduledJob
{
    public string Name => "Nhắc bảo trì đến hạn";
    public TimeSpan Interval => TimeSpan.FromHours(3);

    public async Task RunAsync(CancellationToken ct)
    {
        var today = clock.Today; var limit = today.AddDays(3);
        await using var db = dbf.Create();
        var due = await db.Set<MaintenancePlan>().AsNoTracking().Where(p => p.IsActive && p.NextDueOn <= limit && p.Asset!.Status != AssetStatus.Retired)
            .Select(p => new { p.Id, p.Title, p.NextDueOn, p.Asset!.ProjectId, p.Asset.Code, p.Asset.Name }).ToListAsync(ct);
        foreach (var g in due.GroupBy(d => d.ProjectId))
        {
            var staff = await directory.StaffWithPermissionAsync(g.Key, Permissions.OpsManage, ct);
            foreach (var d in g)
                await notify.NotifyAsync(staff, d.NextDueOn < today ? $"Quá hạn bảo trì: {d.Code}" : $"Sắp đến hạn bảo trì: {d.Code}",
                    $"{d.Name} — {d.Title}, hạn {d.NextDueOn:dd/MM/yyyy}.", "/operations/plans", "ops", $"maint-{d.Id}-{today:yyyyMMdd}", ct: ct);
        }
    }
}

internal sealed class OperationsDashboard(IAppDbFactory dbf, IClock clock, ICurrentUser me) : IDashboardContributor
{
    public async Task<IEnumerable<DashboardItem>> GetAsync(Guid projectId, CancellationToken ct)
    {
        var today = clock.Today; var soon = today.AddDays(7);
        await using var db = dbf.Create();
        var plans = db.Set<MaintenancePlan>().Where(p => p.IsActive && p.Asset!.ProjectId == projectId);
        var assets = db.Set<Asset>().Where(a => a.ProjectId == projectId);
        if (me.Buildings() is { } scope)
        {
            plans = plans.Where(p => p.Asset!.BuildingId == null || scope.Contains(p.Asset.BuildingId.Value));
            assets = assets.Where(a => a.BuildingId == null || scope.Contains(a.BuildingId.Value));
        }
        var overdue = await plans.CountAsync(p => p.NextDueOn < today, ct);
        var dueSoon = await plans.CountAsync(p => p.NextDueOn >= today && p.NextDueOn <= soon, ct);
        var broken = await assets.CountAsync(a => a.Status == AssetStatus.Broken, ct);
        return
        [
            new("ops", "Bảo trì quá hạn", overdue, "/operations/plans", overdue > 0 ? "error" : "info"),
            new("ops", "Bảo trì trong 7 ngày tới", dueSoon, "/operations/plans", dueSoon > 0 ? "warning" : "info"),
            new("ops", "Thiết bị đang hỏng", broken, "/operations?status=Broken", broken > 0 ? "error" : "info"),
        ];
    }
}

public static class OperationsModule
{
    public static IServiceCollection AddOperationsModule(this IServiceCollection s)
    {
        s.AddScoped<OperationsService>();
        s.AddScoped<IScheduledJob, MaintenanceDueJob>();
        s.AddScoped<IDashboardContributor, OperationsDashboard>();
        return s;
    }
}
