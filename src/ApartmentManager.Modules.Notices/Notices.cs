using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApartmentManager.Modules.Notices;

public enum NoticeStatus { Draft = 0, Published = 1, Archived = 2 }

/// <summary>Thông báo của BQL tới cư dân: toàn dự án hoặc một số toà.</summary>
public class Notice : Entity
{
    public Guid ProjectId { get; set; }
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public Guid? CategoryId { get; set; }             // CatalogCategory.NoticeCategory
    /// <summary>Rỗng = toàn dự án.</summary>
    public List<Guid> BuildingIds { get; set; } = [];
    public bool IsPinned { get; set; }
    public bool RequireAck { get; set; }              // yêu cầu cư dân xác nhận đã đọc (cắt nước, bảo trì thang...)
    public NoticeStatus Status { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateOnly? ExpireOn { get; set; }
    public bool PushSent { get; set; }
}

[NotAudited]
public class NoticeRead : Entity
{
    public Guid NoticeId { get; set; }
    public Guid UserId { get; set; }
    public DateTime ReadAt { get; set; }
    public DateTime? AcknowledgedAt { get; set; }
}

public static class NoticesModel
{
    public static void Configure(ModelBuilder mb)
    {
        mb.Entity<Notice>(e =>
        {
            e.ToTable("notices", "notice");
            e.HasIndex(x => new { x.ProjectId, x.Status, x.PublishedAt });
            e.Property(x => x.Title).HasMaxLength(300);
            e.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<CatalogItem>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.SetNull);
        });
        mb.Entity<NoticeRead>(e =>
        {
            e.ToTable("notice_reads", "notice");
            e.HasIndex(x => new { x.NoticeId, x.UserId }).IsUnique();
            e.HasOne<Notice>().WithMany().HasForeignKey(x => x.NoticeId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}

public sealed record NoticeListItem(Guid Id, string Title, string? CategoryName, string Scope, bool IsPinned, bool RequireAck, NoticeStatus Status,
    DateTime? PublishedAt, DateOnly? ExpireOn, int Reads, int Acks);
public sealed record NoticeEdit(Guid Id, string Title, string Content, Guid? CategoryId, List<Guid> BuildingIds, bool IsPinned, bool RequireAck, DateOnly? ExpireOn);
public sealed record ResidentNotice(Guid Id, string Title, string Content, string? CategoryName, bool IsPinned, bool RequireAck, DateTime PublishedAt, bool Read, bool Acknowledged);
public sealed record NoticeReach(int TargetUsers, int Reads, int Acks);

public sealed class NoticeService(IAppDbFactory dbf, ICurrentUser me, IClock clock, INotificationService notify, IResidentAccess residents)
{
    public async Task<PagedResult<NoticeListItem>> ListAsync(NoticeStatus? status, string? search, int page, int pageSize = 30, CancellationToken ct = default)
    {
        me.Require(Permissions.NoticeManage);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var q = db.Set<Notice>().AsNoTracking().Where(n => n.ProjectId == pid);
        if (status is { } s) q = q.Where(n => n.Status == s);
        if (!string.IsNullOrWhiteSpace(search)) { var p = $"%{TextUtil.Normalize(search)}%"; q = q.Where(n => EF.Functions.ILike(EF.Functions.Unaccent(n.Title), p)); }
        var buildings = await db.Set<Building>().AsNoTracking().Where(b => b.ProjectId == pid).ToDictionaryAsync(b => b.Id, b => b.Name, ct);
        var r = await q.OrderByDescending(n => n.IsPinned).ThenByDescending(n => n.PublishedAt ?? n.CreatedAt)
            .Select(n => new
            {
                n.Id, n.Title, Cat = db.Set<CatalogItem>().Where(c => c.Id == n.CategoryId).Select(c => c.Name).FirstOrDefault(), n.BuildingIds, n.IsPinned, n.RequireAck,
                n.Status, n.PublishedAt, n.ExpireOn,
                Reads = db.Set<NoticeRead>().Count(x => x.NoticeId == n.Id), Acks = db.Set<NoticeRead>().Count(x => x.NoticeId == n.Id && x.AcknowledgedAt != null)
            }).ToPagedAsync(page, pageSize, ct);
        return new PagedResult<NoticeListItem>(r.Items.Select(n => new NoticeListItem(n.Id, n.Title, n.Cat,
            n.BuildingIds.Count == 0 ? "Toàn dự án" : string.Join(", ", n.BuildingIds.Select(b => buildings.GetValueOrDefault(b, "?"))),
            n.IsPinned, n.RequireAck, n.Status, n.PublishedAt, n.ExpireOn, n.Reads, n.Acks)).ToList(), r.Total, r.Page, r.PageSize);
    }

    public async Task<NoticeEdit> GetForEditAsync(Guid id, CancellationToken ct = default)
    {
        me.Require(Permissions.NoticeManage);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var n = await db.Set<Notice>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.ProjectId == pid, ct) ?? throw new NotFoundException("thông báo");
        return new NoticeEdit(n.Id, n.Title, n.Content, n.CategoryId, n.BuildingIds, n.IsPinned, n.RequireAck, n.ExpireOn);
    }

    public async Task<Guid> SaveAsync(NoticeEdit m, CancellationToken ct = default)
    {
        me.Require(Permissions.NoticeManage);
        var pid = me.RequireProject();
        new Guard().NotEmpty(m.Title, "Title", "Tiêu đề").MaxLength(m.Title, 300, "Title", "Tiêu đề").NotEmpty(m.Content, "Content", "Nội dung")
            .Require(m.ExpireOn is null || m.ExpireOn >= clock.Today, "ExpireOn", "Ngày hết hạn không được ở quá khứ.").ThrowIfInvalid();
        await using var db = dbf.Create();
        var ids = m.BuildingIds.Distinct().ToList();
        if (ids.Count > 0 && await db.Set<Building>().CountAsync(b => ids.Contains(b.Id) && b.ProjectId == pid, ct) != ids.Count) throw new ValidationException("Toà nhà không thuộc dự án.");
        var n = await db.Set<Notice>().FirstOrDefaultAsync(x => x.Id == m.Id && x.ProjectId == pid, ct);
        if (n is null) { n = new Notice { ProjectId = pid }; db.Set<Notice>().Add(n); }
        n.Title = m.Title.Trim(); n.Content = m.Content.Trim(); n.CategoryId = m.CategoryId; n.BuildingIds = ids; n.IsPinned = m.IsPinned; n.RequireAck = m.RequireAck; n.ExpireOn = m.ExpireOn;
        await db.SaveChangesAsync(ct);
        return n.Id;
    }

    /// <summary>Đăng thông báo: cư dân thấy trên app và nhận thông báo đẩy.</summary>
    public async Task<int> PublishAsync(Guid id, CancellationToken ct = default)
    {
        me.Require(Permissions.NoticePublish);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var n = await db.Set<Notice>().FirstOrDefaultAsync(x => x.Id == id && x.ProjectId == pid, ct) ?? throw new NotFoundException("thông báo");
        if (n.Status == NoticeStatus.Published) throw new AppException("Thông báo đã đăng.");
        n.Status = NoticeStatus.Published; n.PublishedAt = clock.UtcNow;
        var users = await residents.UserIdsOfProjectAsync(pid, n.BuildingIds, ct);
        n.PushSent = true;
        await db.SaveChangesAsync(ct);
        if (users.Count > 0)
            await notify.NotifyAsync(users, n.Title, n.Content.Length > 160 ? n.Content[..160] + "…" : n.Content, $"app://notice/{n.Id}", "notice", $"notice-{n.Id}", ct: ct);
        return users.Count;
    }

    public async Task ArchiveAsync(Guid id, CancellationToken ct = default)
    {
        me.Require(Permissions.NoticePublish);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var n = await db.Set<Notice>().FirstOrDefaultAsync(x => x.Id == id && x.ProjectId == pid, ct) ?? throw new NotFoundException("thông báo");
        n.Status = NoticeStatus.Archived; n.IsPinned = false;
        await db.SaveChangesAsync(ct);
    }

    public async Task<NoticeReach> ReachAsync(Guid id, CancellationToken ct = default)
    {
        me.Require(Permissions.NoticeManage);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var n = await db.Set<Notice>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.ProjectId == pid, ct) ?? throw new NotFoundException("thông báo");
        var target = await residents.UserIdsOfProjectAsync(pid, n.BuildingIds, ct);
        var reads = await db.Set<NoticeRead>().Where(r => r.NoticeId == id).ToListAsync(ct);
        return new NoticeReach(target.Count, reads.Count, reads.Count(r => r.AcknowledgedAt != null));
    }

    // ---------------- cư dân ----------------
    private async Task<(Guid ProjectId, Guid BuildingId)> MyApartmentAsync(IAppDb db, Guid apartmentId, CancellationToken ct)
    {
        if (!(await residents.MyApartmentIdsAsync(ct)).Contains(apartmentId)) throw new ForbiddenException();
        var a = await db.Set<Apartment>().AsNoTracking().Where(x => x.Id == apartmentId).Select(x => new { x.ProjectId, x.BuildingId }).FirstAsync(ct);
        return (a.ProjectId, a.BuildingId);
    }

    public async Task<List<ResidentNotice>> ForResidentAsync(Guid apartmentId, CancellationToken ct = default)
    {
        var uid = me.RequireUserId();
        await using var db = dbf.Create();
        var (pid, bid) = await MyApartmentAsync(db, apartmentId, ct);
        var today = clock.Today;
        return await db.Set<Notice>().AsNoTracking()
            .Where(n => n.ProjectId == pid && n.Status == NoticeStatus.Published && (n.ExpireOn == null || n.ExpireOn >= today) && (n.BuildingIds.Count == 0 || n.BuildingIds.Contains(bid)))
            .OrderByDescending(n => n.IsPinned).ThenByDescending(n => n.PublishedAt).Take(100)
            .Select(n => new ResidentNotice(n.Id, n.Title, n.Content, db.Set<CatalogItem>().Where(c => c.Id == n.CategoryId).Select(c => c.Name).FirstOrDefault(),
                n.IsPinned, n.RequireAck, n.PublishedAt!.Value,
                db.Set<NoticeRead>().Any(r => r.NoticeId == n.Id && r.UserId == uid),
                db.Set<NoticeRead>().Any(r => r.NoticeId == n.Id && r.UserId == uid && r.AcknowledgedAt != null)))
            .ToListAsync(ct);
    }

    public async Task MarkReadAsync(Guid apartmentId, Guid noticeId, bool acknowledge, CancellationToken ct = default)
    {
        var uid = me.RequireUserId();
        await using var db = dbf.Create();
        var (pid, bid) = await MyApartmentAsync(db, apartmentId, ct);
        var n = await db.Set<Notice>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == noticeId && x.ProjectId == pid && x.Status == NoticeStatus.Published, ct)
                ?? throw new NotFoundException("thông báo");
        if (n.BuildingIds.Count > 0 && !n.BuildingIds.Contains(bid)) throw new NotFoundException("thông báo");
        var r = await db.Set<NoticeRead>().FirstOrDefaultAsync(x => x.NoticeId == noticeId && x.UserId == uid, ct);
        if (r is null) { r = new NoticeRead { NoticeId = noticeId, UserId = uid, ReadAt = clock.UtcNow }; db.Set<NoticeRead>().Add(r); }
        if (acknowledge && r.AcknowledgedAt is null) r.AcknowledgedAt = clock.UtcNow;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" }) { /* đọc đồng thời hai lần */ }
    }
}

public static class NoticesModule
{
    public static IServiceCollection AddNoticesModule(this IServiceCollection s)
    {
        s.AddScoped<NoticeService>();
        return s;
    }
}
