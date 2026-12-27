using ApartmentManager.Modules.Core.Application;
using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApartmentManager.Modules.Helpdesk;

public enum TicketPriority { Low = 0, Normal = 1, High = 2, Urgent = 3 }
public enum TicketStatus { New = 0, Assigned = 1, InProgress = 2, Resolved = 3, Closed = 4, Rejected = 5 }
public enum TicketChannel { App = 0, Hotline = 1, Counter = 2, Internal = 3 }

/// <summary>Phản ánh / yêu cầu sửa chữa của cư dân, hoặc sự cố BQL tự ghi nhận.</summary>
public class Ticket : Entity
{
    public Guid ProjectId { get; set; }
    public string Code { get; set; } = "";
    public Guid? ApartmentId { get; set; }
    public Apartment? Apartment { get; set; }
    public Guid? CategoryId { get; set; }            // danh mục: CatalogCategory.TicketCategory
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string? Location { get; set; }            // khu vực chung: sảnh, thang máy...
    public TicketPriority Priority { get; set; } = TicketPriority.Normal;
    public TicketStatus Status { get; set; }
    public TicketChannel Channel { get; set; }
    public Guid? ReporterUserId { get; set; }
    public string? ReporterName { get; set; }
    public string? ReporterPhone { get; set; }
    public Guid? AssigneeId { get; set; }
    public DateTime DueAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string? Resolution { get; set; }
    public int? Rating { get; set; }                 // 1–5 cư dân đánh giá
    public string? RatingComment { get; set; }
    public bool IsOverdue(DateTime now) => Status is TicketStatus.New or TicketStatus.Assigned or TicketStatus.InProgress && DueAt < now;
}

public class TicketComment : Entity
{
    public Guid TicketId { get; set; }
    public string Content { get; set; } = "";
    public bool IsInternal { get; set; }             // ghi chú nội bộ: cư dân không thấy
    public bool FromResident { get; set; }
    public string? SystemEvent { get; set; }         // ghi lại thay đổi trạng thái/phân công
}

public static class HelpdeskModel
{
    public static void Configure(ModelBuilder mb)
    {
        mb.Entity<Ticket>(e =>
        {
            e.ToTable("tickets", "helpdesk");
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => new { x.ProjectId, x.Status });
            e.HasIndex(x => x.ApartmentId);
            e.HasIndex(x => x.AssigneeId);
            e.Property(x => x.Code).HasMaxLength(30);
            e.Property(x => x.Title).HasMaxLength(300);
            e.HasOne(x => x.Apartment).WithMany().HasForeignKey(x => x.ApartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<CatalogItem>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.AssigneeId).OnDelete(DeleteBehavior.SetNull);
        });
        mb.Entity<TicketComment>(e =>
        {
            e.ToTable("ticket_comments", "helpdesk");
            e.HasIndex(x => x.TicketId);
            e.HasOne<Ticket>().WithMany().HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}

public sealed record TicketListItem(Guid Id, string Code, string Title, string? ApartmentCode, string? CategoryName, TicketPriority Priority, TicketStatus Status,
    string? AssigneeName, DateTime CreatedAt, DateTime DueAt, bool Overdue, int? Rating, TicketChannel Channel);
public sealed record CommentView(Guid Id, string Content, bool IsInternal, bool FromResident, string? SystemEvent, string? AuthorName, DateTime CreatedAt);
public sealed record TicketDetail(Ticket Ticket, string? ApartmentCode, string? CategoryName, string? AssigneeName, List<CommentView> Comments, bool Overdue);
public sealed record NewTicket(Guid? ApartmentId, Guid? CategoryId, string Title, string Description, string? Location, TicketPriority Priority,
    TicketChannel Channel, string? ReporterName, string? ReporterPhone);
public sealed record TicketStats(int Open, int Overdue, int ResolvedThisMonth, double? AvgRating, double? AvgHoursToResolve);

public sealed class TicketService(IAppDbFactory dbf, ICurrentUser me, IClock clock, INotificationService notify, IResidentAccess residents, IDirectory directory)
{
    public const string OwnerType = "ticket";

    public static string StatusName(TicketStatus s) => s switch
    {
        TicketStatus.New => "Mới", TicketStatus.Assigned => "Đã phân công", TicketStatus.InProgress => "Đang xử lý",
        TicketStatus.Resolved => "Đã xử lý", TicketStatus.Closed => "Đã đóng", _ => "Từ chối"
    };
    public static string PriorityName(TicketPriority p) => p switch { TicketPriority.Low => "Thấp", TicketPriority.Normal => "Bình thường", TicketPriority.High => "Cao", _ => "Khẩn cấp" };
    public static string ChannelName(TicketChannel c) => c switch { TicketChannel.App => "App cư dân", TicketChannel.Hotline => "Hotline", TicketChannel.Counter => "Quầy lễ tân", _ => "Nội bộ" };

    /// <summary>Thời hạn xử lý (SLA) theo mức ưu tiên.</summary>
    public static TimeSpan Sla(TicketPriority p) => p switch
    {
        TicketPriority.Urgent => TimeSpan.FromHours(4), TicketPriority.High => TimeSpan.FromHours(24),
        TicketPriority.Normal => TimeSpan.FromHours(72), _ => TimeSpan.FromDays(7)
    };

    public async Task<PagedResult<TicketListItem>> ListAsync(TicketStatus? status, bool openOnly, bool mineOnly, bool overdueOnly, Guid? categoryId, string? search, int page, int pageSize = 30, CancellationToken ct = default)
    {
        me.Require(Permissions.TicketView);
        var pid = me.RequireProject();
        var now = clock.UtcNow;
        await using var db = dbf.Create();
        var q = db.Set<Ticket>().AsNoTracking().Where(t => t.ProjectId == pid).InScopeOrShared(db, me, t => t.ApartmentId);
        if (status is { } s) q = q.Where(t => t.Status == s);
        if (openOnly || overdueOnly) q = q.Where(t => t.Status == TicketStatus.New || t.Status == TicketStatus.Assigned || t.Status == TicketStatus.InProgress);
        if (overdueOnly) q = q.Where(t => t.DueAt < now);
        if (mineOnly) q = q.Where(t => t.AssigneeId == me.UserId);
        if (categoryId is { } c) q = q.Where(t => t.CategoryId == c);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var p = $"%{TextUtil.Normalize(search)}%";
            q = q.Where(t => EF.Functions.ILike(t.Code, p) || EF.Functions.ILike(EF.Functions.Unaccent(t.Title), p) || (t.Apartment != null && EF.Functions.ILike(t.Apartment.Code, p)));
        }
        return await Project(db, q.OrderBy(t => t.Status >= TicketStatus.Resolved).ThenByDescending(t => t.Priority).ThenByDescending(t => t.CreatedAt), now).ToPagedAsync(page, pageSize, ct);
    }

    private static IQueryable<TicketListItem> Project(IAppDb db, IQueryable<Ticket> q, DateTime now) => q.Select(t => new TicketListItem(
        t.Id, t.Code, t.Title, t.Apartment != null ? t.Apartment.Code : null,
        db.Set<CatalogItem>().Where(c => c.Id == t.CategoryId).Select(c => c.Name).FirstOrDefault(),
        t.Priority, t.Status, db.Set<AppUser>().Where(u => u.Id == t.AssigneeId).Select(u => u.FullName).FirstOrDefault(),
        t.CreatedAt, t.DueAt, (t.Status == TicketStatus.New || t.Status == TicketStatus.Assigned || t.Status == TicketStatus.InProgress) && t.DueAt < now,
        t.Rating, t.Channel));

    private async Task<Ticket> LoadAsync(IAppDb db, Guid id, bool tracking, CancellationToken ct)
    {
        var q = tracking ? db.Set<Ticket>() : db.Set<Ticket>().AsNoTracking();
        var t = await q.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("phản ánh");
        if (me.IsResident)
        {
            var mine = t.ReporterUserId == me.UserId || (t.ApartmentId is { } a && (await residents.MyApartmentIdsAsync(ct)).Contains(a));
            if (!mine) throw new NotFoundException("phản ánh");
        }
        else
        {
            me.Require(Permissions.TicketView);
            if (!me.CanAccessProject(t.ProjectId)) throw new ForbiddenException();
            if (t.ProjectId == me.ProjectId) await db.EnsureApartmentAsync(me, t.ApartmentId, ct);
        }
        return t;
    }

    public async Task<TicketDetail> GetAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        var t = await LoadAsync(db, id, false, ct);
        var apt = t.ApartmentId is { } a ? await db.Set<Apartment>().Where(x => x.Id == a).Select(x => x.Code).FirstOrDefaultAsync(ct) : null;
        var cat = t.CategoryId is { } c ? await db.Set<CatalogItem>().Where(x => x.Id == c).Select(x => x.Name).FirstOrDefaultAsync(ct) : null;
        var assignee = t.AssigneeId is { } u ? await db.Set<AppUser>().Where(x => x.Id == u).Select(x => x.FullName).FirstOrDefaultAsync(ct) : null;
        var cq = db.Set<TicketComment>().AsNoTracking().Where(x => x.TicketId == id);
        if (me.IsResident) cq = cq.Where(x => !x.IsInternal);
        var comments = await cq.OrderBy(x => x.CreatedAt)
            .Select(x => new CommentView(x.Id, x.Content, x.IsInternal, x.FromResident, x.SystemEvent,
                db.Set<AppUser>().Where(u2 => u2.Id == x.CreatedBy).Select(u2 => u2.FullName).FirstOrDefault(), x.CreatedAt)).ToListAsync(ct);
        if (me.IsResident) t.ReporterPhone = null;
        return new TicketDetail(t, apt, cat, me.IsResident ? (assignee is null ? null : "Kỹ thuật BQL") : assignee, comments, t.IsOverdue(clock.UtcNow));
    }

    /// <summary>Tạo phản ánh: cư dân (từ app, bắt buộc căn hộ của mình) hoặc nhân viên ghi nhận (hotline/quầy/nội bộ).</summary>
    public async Task<Guid> CreateAsync(NewTicket m, CancellationToken ct = default)
    {
        var uid = me.RequireUserId();
        new Guard().NotEmpty(m.Title, "Title", "Tiêu đề").MaxLength(m.Title, 300, "Title", "Tiêu đề")
            .NotEmpty(m.Description, "Description", "Nội dung").MaxLength(m.Description, 4000, "Description", "Nội dung").ThrowIfInvalid();
        await using var db = dbf.Create();
        Guid pid;
        var t = new Ticket { Title = m.Title.Trim(), Description = m.Description.Trim(), Location = TextUtil.Trim(m.Location), CategoryId = m.CategoryId };
        if (me.IsResident)
        {
            if (m.ApartmentId is not { } a || !(await residents.MyApartmentIdsAsync(ct)).Contains(a)) throw new ValidationException("Chọn căn hộ của bạn.");
            pid = await db.Set<Apartment>().Where(x => x.Id == a).Select(x => x.ProjectId).FirstAsync(ct);
            var u = await db.Set<AppUser>().AsNoTracking().FirstAsync(x => x.Id == uid, ct);
            t.ApartmentId = a; t.Channel = TicketChannel.App; t.ReporterUserId = uid; t.ReporterName = u.FullName; t.ReporterPhone = u.Phone;
            t.Priority = m.Priority == TicketPriority.Urgent ? TicketPriority.High : m.Priority; // khẩn cấp do BQL đánh giá lại
        }
        else
        {
            me.Require(Permissions.TicketManage);
            pid = me.RequireProject();
            await db.EnsureApartmentAsync(me, m.ApartmentId, ct);
            if (m.ApartmentId is { } a && !await db.Set<Apartment>().AnyAsync(x => x.Id == a && x.ProjectId == pid, ct)) throw new ValidationException("Căn hộ không thuộc dự án.");
            t.ApartmentId = m.ApartmentId; t.Channel = m.Channel == TicketChannel.App ? TicketChannel.Counter : m.Channel; t.Priority = m.Priority;
            t.ReporterName = TextUtil.Trim(m.ReporterName); t.ReporterPhone = TextUtil.Trim(m.ReporterPhone);
        }
        if (t.CategoryId is { } c && !await db.Set<CatalogItem>().AnyAsync(x => x.Id == c && x.Category == CatalogCategory.TicketCategory, ct)) t.CategoryId = null;
        t.ProjectId = pid;
        t.DueAt = clock.UtcNow + Sla(t.Priority);
        var project = await db.Set<Project>().Where(p => p.Id == pid).Select(p => p.Code).FirstAsync(ct);
        var prefix = $"PA-{project}-{clock.Today:yyMM}-";
        var seq = await db.Set<Ticket>().CountAsync(x => x.Code.StartsWith(prefix), ct) + 1;
        t.Code = $"{prefix}{seq:0000}";
        while (await db.Set<Ticket>().AnyAsync(x => x.Code == t.Code, ct)) t.Code = $"{prefix}{++seq:0000}";
        db.Set<Ticket>().Add(t);
        await db.SaveChangesAsync(ct);
        var staff = await directory.StaffWithPermissionAsync(pid, Permissions.TicketManage, ct);
        await notify.NotifyAsync(staff.Where(s => s != uid), $"Phản ánh mới {t.Code}", t.Title, $"/tickets/{t.Id}", "helpdesk", ct: ct);
        return t.Id;
    }

    private void Log(IAppDb db, Guid ticketId, string text) =>
        db.Set<TicketComment>().Add(new TicketComment { TicketId = ticketId, Content = text, SystemEvent = text });

    public async Task AssignAsync(Guid id, Guid assigneeId, TicketPriority priority, CancellationToken ct = default)
    {
        me.Require(Permissions.TicketManage);
        await using var db = dbf.Create();
        var t = await LoadAsync(db, id, true, ct);
        if (t.Status is TicketStatus.Closed or TicketStatus.Rejected) throw new AppException("Phản ánh đã đóng.");
        var handlers = await directory.StaffWithPermissionAsync(t.ProjectId, Permissions.TicketHandle, ct);
        if (!handlers.Contains(assigneeId)) throw new ValidationException("Người được giao không có quyền xử lý phản ánh ở dự án này.");
        var name = (await directory.NamesAsync([assigneeId], ct)).GetValueOrDefault(assigneeId);
        if (t.Priority != priority) { t.Priority = priority; t.DueAt = t.CreatedAt + Sla(priority); }
        t.AssigneeId = assigneeId;
        if (t.Status is TicketStatus.New or TicketStatus.Resolved) t.Status = TicketStatus.Assigned;
        Log(db, t.Id, $"Phân công cho {name} (ưu tiên {PriorityName(priority).ToLowerInvariant()}).");
        await db.SaveChangesAsync(ct);
        await notify.NotifyAsync([assigneeId], $"Bạn được giao phản ánh {t.Code}", t.Title, $"/tickets/{t.Id}", "helpdesk", ct: ct);
    }

    /// <summary>Cập nhật tiến độ: bắt đầu xử lý, đã xử lý (kèm kết quả), từ chối, đóng.</summary>
    public async Task ChangeStatusAsync(Guid id, TicketStatus to, string? note, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        var t = await LoadAsync(db, id, true, ct);
        if (me.IsResident) throw new ForbiddenException();
        var isManager = me.HasPermission(Permissions.TicketManage);
        var isAssignee = t.AssigneeId == me.UserId && me.HasPermission(Permissions.TicketHandle);
        if (!isManager && !isAssignee) throw new ForbiddenException();
        var allowed = (t.Status, to) switch
        {
            (TicketStatus.New or TicketStatus.Assigned, TicketStatus.InProgress) => true,
            (TicketStatus.New or TicketStatus.Assigned or TicketStatus.InProgress, TicketStatus.Resolved) => true,
            (TicketStatus.New or TicketStatus.Assigned or TicketStatus.InProgress, TicketStatus.Rejected) => isManager,
            (TicketStatus.Resolved, TicketStatus.Closed) => isManager,
            (TicketStatus.Resolved, TicketStatus.InProgress) => true,
            _ => false
        };
        if (!allowed) throw new AppException($"Không chuyển được từ '{StatusName(t.Status)}' sang '{StatusName(to)}'.");
        if (to is TicketStatus.Resolved or TicketStatus.Rejected && string.IsNullOrWhiteSpace(note)) throw new ValidationException(to == TicketStatus.Resolved ? "Nhập kết quả xử lý." : "Nhập lý do từ chối.");
        t.Status = to;
        if (to == TicketStatus.InProgress && t.AssigneeId is null) t.AssigneeId = me.UserId;
        if (to == TicketStatus.Resolved) { t.ResolvedAt = clock.UtcNow; t.Resolution = note!.Trim(); }
        if (to is TicketStatus.Closed or TicketStatus.Rejected) { t.ClosedAt = clock.UtcNow; if (to == TicketStatus.Rejected) t.Resolution = note!.Trim(); }
        Log(db, t.Id, $"Chuyển trạng thái: {StatusName(to)}{(string.IsNullOrWhiteSpace(note) ? "" : " — " + note.Trim())}");
        await db.SaveChangesAsync(ct);
        await NotifyResidentAsync(t, $"Phản ánh {t.Code}: {StatusName(to).ToLowerInvariant()}", to == TicketStatus.Resolved ? $"{t.Resolution} Vui lòng đánh giá kết quả xử lý." : t.Title, ct);
    }

    private async Task NotifyResidentAsync(Ticket t, string title, string message, CancellationToken ct)
    {
        var users = new HashSet<Guid>();
        if (t.ReporterUserId is { } r) users.Add(r);
        if (t.ApartmentId is { } a && t.ReporterUserId is null) foreach (var u in await residents.UserIdsOfApartmentsAsync([a], ct)) users.Add(u);
        if (users.Count > 0) await notify.NotifyAsync(users, title, message, $"app://ticket/{t.Id}", "helpdesk", ct: ct);
    }

    public async Task AddCommentAsync(Guid id, string content, bool isInternal, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(content)) throw new ValidationException("Nhập nội dung.");
        await using var db = dbf.Create();
        var t = await LoadAsync(db, id, true, ct);
        if (t.Status is TicketStatus.Closed or TicketStatus.Rejected && me.IsResident) throw new AppException("Phản ánh đã đóng.");
        db.Set<TicketComment>().Add(new TicketComment { TicketId = id, Content = content.Trim(), IsInternal = isInternal && !me.IsResident, FromResident = me.IsResident });
        await db.SaveChangesAsync(ct);
        if (me.IsResident)
        {
            var to = t.AssigneeId is { } a ? [a] : await directory.StaffWithPermissionAsync(t.ProjectId, Permissions.TicketManage, ct);
            await notify.NotifyAsync(to, $"Cư dân trao đổi trên {t.Code}", content.Trim(), $"/tickets/{t.Id}", "helpdesk", ct: ct);
        }
        else if (!isInternal) await NotifyResidentAsync(t, $"BQL phản hồi phản ánh {t.Code}", content.Trim(), ct);
    }

    /// <summary>Cư dân đánh giá sau khi BQL báo đã xử lý: đánh giá ≥ 3 sao thì đóng, thấp hơn thì mở lại.</summary>
    public async Task RateAsync(Guid id, int rating, string? comment, CancellationToken ct = default)
    {
        if (!me.IsResident) throw new ForbiddenException();
        if (rating is < 1 or > 5) throw new ValidationException("Đánh giá từ 1 đến 5 sao.");
        await using var db = dbf.Create();
        var t = await LoadAsync(db, id, true, ct);
        if (t.Status != TicketStatus.Resolved) throw new AppException("Chỉ đánh giá phản ánh đã xử lý.");
        t.Rating = rating; t.RatingComment = TextUtil.Trim(comment);
        if (rating >= 3) { t.Status = TicketStatus.Closed; t.ClosedAt = clock.UtcNow; Log(db, t.Id, $"Cư dân đánh giá {rating}★ — đóng phản ánh."); }
        else { t.Status = TicketStatus.InProgress; t.DueAt = clock.UtcNow + Sla(t.Priority); Log(db, t.Id, $"Cư dân đánh giá {rating}★ — mở lại để xử lý tiếp."); }
        await db.SaveChangesAsync(ct);
        var to = new List<Guid>(await directory.StaffWithPermissionAsync(t.ProjectId, Permissions.TicketManage, ct));
        if (t.AssigneeId is { } a) to.Add(a);
        await notify.NotifyAsync(to.Distinct(), $"{t.Code}: cư dân đánh giá {rating}★", t.RatingComment ?? t.Title, $"/tickets/{t.Id}", "helpdesk", ct: ct);
    }

    public async Task<List<TicketListItem>> MyTicketsAsync(Guid apartmentId, CancellationToken ct = default)
    {
        if (!(await residents.MyApartmentIdsAsync(ct)).Contains(apartmentId)) throw new ForbiddenException();
        await using var db = dbf.Create();
        var list = await Project(db, db.Set<Ticket>().AsNoTracking().Where(t => t.ApartmentId == apartmentId).OrderByDescending(t => t.CreatedAt).Take(100), clock.UtcNow).ToListAsync(ct);
        return list.Select(t => t with { AssigneeName = null }).ToList();
    }

    public async Task<TicketStats> StatsAsync(CancellationToken ct = default)
    {
        me.Require(Permissions.TicketView);
        var pid = me.RequireProject();
        var now = clock.UtcNow;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        await using var db = dbf.Create();
        var q = db.Set<Ticket>().AsNoTracking().Where(t => t.ProjectId == pid).InScopeOrShared(db, me, t => t.ApartmentId);
        var open = q.Where(t => t.Status == TicketStatus.New || t.Status == TicketStatus.Assigned || t.Status == TicketStatus.InProgress);
        var resolved = await q.Where(t => t.ResolvedAt >= monthStart).Select(t => new { t.CreatedAt, t.ResolvedAt }).ToListAsync(ct);
        return new TicketStats(await open.CountAsync(ct), await open.CountAsync(t => t.DueAt < now, ct), resolved.Count,
            await q.Where(t => t.Rating != null).AverageAsync(t => (double?)t.Rating, ct),
            resolved.Count == 0 ? null : resolved.Average(r => (r.ResolvedAt!.Value - r.CreatedAt).TotalHours));
    }
}

internal sealed class TicketAttachmentPolicy(IAppDbFactory dbf, IResidentAccess residents) : IAttachmentAccessPolicy
{
    public string OwnerType => TicketService.OwnerType;

    public async Task<bool> CanViewAsync(Guid ownerId, ICurrentUser user, CancellationToken ct)
    {
        await using var db = dbf.Create();
        var t = await db.Set<Ticket>().AsNoTracking().Where(x => x.Id == ownerId).Select(x => new { x.ProjectId, x.ApartmentId, x.ReporterUserId }).FirstOrDefaultAsync(ct);
        if (t is null) return false;
        if (user.IsResident) return t.ReporterUserId == user.UserId || (t.ApartmentId is { } a && (await residents.MyApartmentIdsAsync(ct)).Contains(a));
        return user.HasPermission(Permissions.TicketView) && user.CanAccessProject(t.ProjectId);
    }

    public async Task<bool> CanEditAsync(Guid ownerId, ICurrentUser user, CancellationToken ct)
    {
        if (!await CanViewAsync(ownerId, user, ct)) return false;
        await using var db = dbf.Create();
        var status = await db.Set<Ticket>().Where(x => x.Id == ownerId).Select(x => x.Status).FirstAsync(ct);
        return status is not (TicketStatus.Closed or TicketStatus.Rejected) && (user.IsResident || user.HasPermission(Permissions.TicketHandle) || user.HasPermission(Permissions.TicketManage));
    }
}

/// <summary>Nhắc người xử lý và trưởng BQL phản ánh quá hạn SLA.</summary>
internal sealed class TicketSlaJob(IAppDbFactory dbf, IClock clock, INotificationService notify, IDirectory directory) : IScheduledJob
{
    public string Name => "Nhắc phản ánh quá hạn";
    public TimeSpan Interval => TimeSpan.FromMinutes(30);

    public async Task RunAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        await using var db = dbf.Create();
        var overdue = await db.Set<Ticket>().AsNoTracking()
            .Where(t => (t.Status == TicketStatus.New || t.Status == TicketStatus.Assigned || t.Status == TicketStatus.InProgress) && t.DueAt < now)
            .Select(t => new { t.Id, t.ProjectId, t.Code, t.Title, t.AssigneeId }).Take(500).ToListAsync(ct);
        foreach (var t in overdue)
        {
            var to = new List<Guid>(await directory.StaffWithPermissionAsync(t.ProjectId, Permissions.TicketManage, ct));
            if (t.AssigneeId is { } a) to.Add(a);
            await notify.NotifyAsync(to.Distinct(), $"Phản ánh {t.Code} quá hạn xử lý", t.Title, $"/tickets/{t.Id}", "helpdesk", $"ticket-overdue-{t.Id}", ct: ct);
        }
    }
}

internal sealed class HelpdeskDashboard(IAppDbFactory dbf, IClock clock, ICurrentUser me) : IDashboardContributor
{
    public async Task<IEnumerable<DashboardItem>> GetAsync(Guid projectId, CancellationToken ct)
    {
        var now = clock.UtcNow;
        await using var db = dbf.Create();
        var open = db.Set<Ticket>().InScopeOrShared(db, me, t => t.ApartmentId).Where(t => t.ProjectId == projectId && (t.Status == TicketStatus.New || t.Status == TicketStatus.Assigned || t.Status == TicketStatus.InProgress));
        var n = await open.CountAsync(t => t.Status == TicketStatus.New, ct);
        var od = await open.CountAsync(t => t.DueAt < now, ct);
        return
        [
            new("helpdesk", "Phản ánh mới chưa phân công", n, "/tickets?status=New", n > 0 ? "warning" : "info"),
            new("helpdesk", "Phản ánh quá hạn SLA", od, "/tickets?overdue=true", od > 0 ? "error" : "info"),
        ];
    }
}

public static class HelpdeskModule
{
    public static IServiceCollection AddHelpdeskModule(this IServiceCollection s)
    {
        s.AddScoped<TicketService>();
        s.AddScoped<IAttachmentAccessPolicy, TicketAttachmentPolicy>();
        s.AddScoped<IScheduledJob, TicketSlaJob>();
        s.AddScoped<IDashboardContributor, HelpdeskDashboard>();
        return s;
    }
}
