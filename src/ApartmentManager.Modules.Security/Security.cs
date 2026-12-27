using ApartmentManager.Modules.Core.Application;
using System.Security.Cryptography;
using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApartmentManager.Modules.Security;

public enum VisitStatus { Registered = 0, CheckedIn = 1, CheckedOut = 2, Cancelled = 3, Expired = 4 }
public enum ParcelStatus { Received = 0, PickedUp = 1, Returned = 2 }

/// <summary>Khách đến căn hộ: cư dân đăng ký trước trên app (có mã/QR) hoặc bảo vệ ghi nhận khách vãng lai.</summary>
public class Visit : Entity
{
    public Guid ProjectId { get; set; }
    public Guid ApartmentId { get; set; }
    public Apartment? Apartment { get; set; }
    public string VisitorName { get; set; } = "";
    public string? Phone { get; set; }
    public string? IdLast4 { get; set; }               // chỉ lưu 4 số cuối giấy tờ
    public int GroupSize { get; set; } = 1;
    public string? VehiclePlate { get; set; }
    public Guid? PurposeId { get; set; }               // CatalogCategory.VisitPurpose
    public string? Note { get; set; }
    public DateOnly VisitDate { get; set; }
    public DateOnly? ValidUntil { get; set; }          // khách nhiều ngày (giúp việc, thợ sửa)
    public VisitStatus Status { get; set; }
    public string AccessCode { get; set; } = "";
    public Guid? RegisteredByUserId { get; set; }
    public bool IsWalkIn { get; set; }
    public DateTime? CheckInAt { get; set; }
    public DateTime? CheckOutAt { get; set; }
    public Guid? GuardId { get; set; }
}

/// <summary>Bưu phẩm bảo vệ / lễ tân nhận hộ, cư dân ra quầy nhận.</summary>
public class Parcel : Entity
{
    public Guid ProjectId { get; set; }
    public Guid ApartmentId { get; set; }
    public Apartment? Apartment { get; set; }
    public string? Carrier { get; set; }
    public string? TrackingNo { get; set; }
    public string? Description { get; set; }
    public string? RecipientName { get; set; }
    public DateTime ReceivedAt { get; set; }
    public ParcelStatus Status { get; set; }
    public DateTime? PickedUpAt { get; set; }
    public string? PickedUpBy { get; set; }
    public string? Shelf { get; set; }                  // vị trí kệ
}

public static class SecurityModel
{
    public static void Configure(ModelBuilder mb)
    {
        mb.Entity<Visit>(e =>
        {
            e.ToTable("visits", "security");
            e.HasIndex(x => new { x.ProjectId, x.AccessCode }).IsUnique();
            e.HasIndex(x => new { x.ProjectId, x.VisitDate, x.Status });
            e.HasIndex(x => x.ApartmentId);
            e.Property(x => x.VisitorName).HasMaxLength(200);
            e.Property(x => x.AccessCode).HasMaxLength(10);
            e.Property(x => x.IdLast4).HasMaxLength(4);
            e.HasOne(x => x.Apartment).WithMany().HasForeignKey(x => x.ApartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<CatalogItem>().WithMany().HasForeignKey(x => x.PurposeId).OnDelete(DeleteBehavior.SetNull);
        });
        mb.Entity<Parcel>(e =>
        {
            e.ToTable("parcels", "security");
            e.HasIndex(x => new { x.ProjectId, x.Status });
            e.HasIndex(x => new { x.ApartmentId, x.Status });
            e.HasOne(x => x.Apartment).WithMany().HasForeignKey(x => x.ApartmentId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

public sealed record VisitView(Guid Id, Guid ApartmentId, string ApartmentCode, string VisitorName, string? Phone, string? IdLast4, int GroupSize, string? VehiclePlate,
    string? Purpose, string? Note, DateOnly VisitDate, DateOnly? ValidUntil, VisitStatus Status, string AccessCode, bool IsWalkIn, DateTime? CheckInAt, DateTime? CheckOutAt);
public sealed record NewVisit(Guid ApartmentId, string VisitorName, string? Phone, int GroupSize, string? VehiclePlate, Guid? PurposeId, string? Note,
    DateOnly VisitDate, DateOnly? ValidUntil, string? IdNumber);
public sealed record ParcelView(Guid Id, Guid ApartmentId, string ApartmentCode, string? Carrier, string? TrackingNo, string? Description, string? RecipientName,
    DateTime ReceivedAt, ParcelStatus Status, DateTime? PickedUpAt, string? PickedUpBy, string? Shelf);

public sealed class SecurityService(IAppDbFactory dbf, ICurrentUser me, IClock clock, INotificationService notify, IResidentAccess residents)
{
    public static string VisitStatusName(VisitStatus s) => s switch
    {
        VisitStatus.Registered => "Đã đăng ký", VisitStatus.CheckedIn => "Đang trong toà", VisitStatus.CheckedOut => "Đã ra", VisitStatus.Cancelled => "Đã huỷ", _ => "Hết hạn"
    };
    public static string ParcelStatusName(ParcelStatus s) => s switch { ParcelStatus.Received => "Chờ nhận", ParcelStatus.PickedUp => "Đã nhận", _ => "Đã hoàn" };

    private static string NewCode()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        return string.Create(6, 0, (s, _) => { for (var i = 0; i < s.Length; i++) s[i] = chars[RandomNumberGenerator.GetInt32(chars.Length)]; });
    }

    private static IQueryable<VisitView> Views(IAppDb db, IQueryable<Visit> q) => q.Select(v => new VisitView(v.Id, v.ApartmentId, v.Apartment!.Code, v.VisitorName, v.Phone,
        v.IdLast4, v.GroupSize, v.VehiclePlate, db.Set<CatalogItem>().Where(c => c.Id == v.PurposeId).Select(c => c.Name).FirstOrDefault(), v.Note, v.VisitDate, v.ValidUntil,
        v.Status, v.AccessCode, v.IsWalkIn, v.CheckInAt, v.CheckOutAt));

    /// <summary>Cư dân đăng ký khách (app) hoặc bảo vệ ghi khách vãng lai (check-in luôn).</summary>
    public async Task<VisitView> RegisterAsync(NewVisit m, CancellationToken ct = default)
    {
        var uid = me.RequireUserId();
        var today = clock.Today;
        new Guard().NotEmpty(m.VisitorName, "VisitorName", "Tên khách")
            .Require(m.GroupSize is >= 1 and <= 50, "GroupSize", "Số người 1–50.")
            .Require(m.VisitDate >= today && m.VisitDate <= today.AddDays(30), "VisitDate", "Ngày đến trong 30 ngày tới.")
            .Require(m.ValidUntil is null || (m.ValidUntil >= m.VisitDate && m.ValidUntil <= m.VisitDate.AddDays(90)), "ValidUntil", "Hiệu lực tối đa 90 ngày kể từ ngày đến.")
            .ThrowIfInvalid();
        await using var db = dbf.Create();
        Guid pid;
        bool walkIn;
        if (me.IsResident)
        {
            if (!(await residents.MyApartmentIdsAsync(ct)).Contains(m.ApartmentId)) throw new ForbiddenException();
            pid = await db.Set<Apartment>().Where(a => a.Id == m.ApartmentId).Select(a => a.ProjectId).FirstAsync(ct);
            walkIn = false;
        }
        else
        {
            me.Require(Permissions.SecurityDesk);
            pid = me.RequireProject();
            if (!await db.Set<Apartment>().AnyAsync(a => a.Id == m.ApartmentId && a.ProjectId == pid, ct)) throw new ValidationException("Căn hộ không thuộc dự án.");
            await db.EnsureApartmentAsync(me, m.ApartmentId, ct);
            walkIn = true;
        }
        var id = TextUtil.Trim(m.IdNumber);
        var v = new Visit
        {
            ProjectId = pid, ApartmentId = m.ApartmentId, VisitorName = m.VisitorName.Trim(), Phone = TextUtil.Trim(m.Phone), GroupSize = m.GroupSize,
            VehiclePlate = TextUtil.Trim(m.VehiclePlate)?.ToUpperInvariant(), PurposeId = m.PurposeId, Note = TextUtil.Trim(m.Note),
            VisitDate = walkIn ? today : m.VisitDate, ValidUntil = walkIn ? null : m.ValidUntil, IdLast4 = id is { Length: >= 4 } ? id[^4..] : id,
            RegisteredByUserId = uid, IsWalkIn = walkIn, Status = walkIn ? VisitStatus.CheckedIn : VisitStatus.Registered,
            CheckInAt = walkIn ? clock.UtcNow : null, GuardId = walkIn ? uid : null
        };
        do v.AccessCode = NewCode(); while (await db.Set<Visit>().AnyAsync(x => x.ProjectId == pid && x.AccessCode == v.AccessCode, ct));
        db.Set<Visit>().Add(v);
        await db.SaveChangesAsync(ct);
        if (walkIn)
        {
            var users = await residents.UserIdsOfApartmentsAsync([v.ApartmentId], ct);
            await notify.NotifyAsync(users, "Có khách đến căn hộ", $"{v.VisitorName} ({v.GroupSize} người) vừa vào toà lúc {clock.UtcNow.AddHours(7):HH:mm}.", $"app://visit/{v.Id}", "security", ct: ct);
        }
        return (await Views(db, db.Set<Visit>().AsNoTracking().Where(x => x.Id == v.Id)).FirstAsync(ct));
    }

    public async Task<VisitView?> FindByCodeAsync(string code, CancellationToken ct = default)
    {
        me.Require(Permissions.SecurityDesk);
        var pid = me.RequireProject();
        var c = (code ?? "").Trim().ToUpperInvariant();
        await using var db = dbf.Create();
        return await Views(db, db.Set<Visit>().AsNoTracking().Where(v => v.ProjectId == pid && v.AccessCode == c).InScope(db, me, v => v.ApartmentId)).FirstOrDefaultAsync(ct);
    }

    public async Task<PagedResult<VisitView>> VisitsAsync(DateOnly? date, VisitStatus? status, string? search, int page, int pageSize = 30, CancellationToken ct = default)
    {
        me.Require(Permissions.SecurityDesk);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var q = db.Set<Visit>().AsNoTracking().Where(v => v.ProjectId == pid).InScope(db, me, v => v.ApartmentId);
        if (date is { } d) q = q.Where(v => v.VisitDate == d || (v.ValidUntil != null && v.VisitDate <= d && v.ValidUntil >= d) || (v.Status == VisitStatus.CheckedIn));
        if (status is { } s) q = q.Where(v => v.Status == s);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var p = $"%{TextUtil.Normalize(search)}%";
            q = q.Where(v => EF.Functions.ILike(EF.Functions.Unaccent(v.VisitorName), p) || EF.Functions.ILike(v.AccessCode, p) || EF.Functions.ILike(v.Apartment!.Code, p)
                             || (v.Phone != null && EF.Functions.ILike(v.Phone, p)) || (v.VehiclePlate != null && EF.Functions.ILike(v.VehiclePlate, p)));
        }
        return await Views(db, q.OrderBy(v => v.Status).ThenByDescending(v => v.CheckInAt ?? v.CreatedAt)).ToPagedAsync(page, pageSize, ct);
    }

    public async Task CheckInAsync(Guid id, CancellationToken ct = default)
    {
        me.Require(Permissions.SecurityDesk);
        await using var db = dbf.Create();
        var v = await db.Set<Visit>().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("khách");
        if (v.ProjectId != me.RequireProject()) throw new ForbiddenException();
        await db.EnsureApartmentAsync(me, v.ApartmentId, ct);
        var today = clock.Today;
        var multiDay = v.ValidUntil is not null;
        if (v.Status == VisitStatus.CheckedIn) throw new AppException("Khách đang ở trong toà.");
        if (v.Status is VisitStatus.Cancelled or VisitStatus.Expired || (v.Status == VisitStatus.CheckedOut && !multiDay)) throw new AppException("Mã khách không còn hiệu lực.");
        if (today < v.VisitDate || today > (v.ValidUntil ?? v.VisitDate)) throw new AppException($"Mã chỉ có hiệu lực {v.VisitDate:dd/MM}{(multiDay ? $"–{v.ValidUntil:dd/MM}" : "")}.");
        v.Status = VisitStatus.CheckedIn; v.CheckInAt = clock.UtcNow; v.CheckOutAt = null; v.GuardId = me.UserId;
        await db.SaveChangesAsync(ct);
        var users = await residents.UserIdsOfApartmentsAsync([v.ApartmentId], ct);
        await notify.NotifyAsync(users, "Khách đã đến", $"{v.VisitorName} vừa vào toà lúc {clock.UtcNow.AddHours(7):HH:mm}.", $"app://visit/{v.Id}", "security", ct: ct);
    }

    public async Task CheckOutAsync(Guid id, CancellationToken ct = default)
    {
        me.Require(Permissions.SecurityDesk);
        await using var db = dbf.Create();
        var v = await db.Set<Visit>().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("khách");
        if (v.ProjectId != me.RequireProject()) throw new ForbiddenException();
        await db.EnsureApartmentAsync(me, v.ApartmentId, ct);
        if (v.Status != VisitStatus.CheckedIn) throw new AppException("Khách chưa check-in.");
        v.Status = VisitStatus.CheckedOut; v.CheckOutAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task CancelVisitAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        var v = await db.Set<Visit>().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("khách");
        if (me.IsResident) { if (!(await residents.MyApartmentIdsAsync(ct)).Contains(v.ApartmentId)) throw new NotFoundException("khách"); }
        else { me.Require(Permissions.SecurityDesk); if (v.ProjectId != me.RequireProject()) throw new ForbiddenException(); await db.EnsureApartmentAsync(me, v.ApartmentId, ct); }
        if (v.Status != VisitStatus.Registered && !(v.Status == VisitStatus.CheckedOut && v.ValidUntil != null)) throw new AppException("Không huỷ được lượt khách này.");
        v.Status = VisitStatus.Cancelled;
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<VisitView>> MyVisitsAsync(Guid apartmentId, CancellationToken ct = default)
    {
        if (!(await residents.MyApartmentIdsAsync(ct)).Contains(apartmentId)) throw new ForbiddenException();
        var since = clock.Today.AddDays(-30);
        await using var db = dbf.Create();
        return await Views(db, db.Set<Visit>().AsNoTracking().Where(v => v.ApartmentId == apartmentId && (v.VisitDate >= since || v.ValidUntil >= since))
            .OrderByDescending(v => v.VisitDate).Take(50)).ToListAsync(ct);
    }

    // ------------------------------ Bưu phẩm ------------------------------
    private static IQueryable<ParcelView> ParcelViews(IQueryable<Parcel> q) => q.Select(p => new ParcelView(p.Id, p.ApartmentId, p.Apartment!.Code, p.Carrier, p.TrackingNo,
        p.Description, p.RecipientName, p.ReceivedAt, p.Status, p.PickedUpAt, p.PickedUpBy, p.Shelf));

    public async Task<Guid> ReceiveParcelAsync(Guid apartmentId, string? carrier, string? trackingNo, string? description, string? recipientName, string? shelf, CancellationToken ct = default)
    {
        me.Require(Permissions.SecurityDesk);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var code = await db.Set<Apartment>().Where(a => a.Id == apartmentId && a.ProjectId == pid).Select(a => a.Code).FirstOrDefaultAsync(ct) ?? throw new ValidationException("Chọn căn hộ.");
        await db.EnsureApartmentAsync(me, apartmentId, ct);
        var p = new Parcel
        {
            ProjectId = pid, ApartmentId = apartmentId, Carrier = TextUtil.Trim(carrier), TrackingNo = TextUtil.Trim(trackingNo), Description = TextUtil.Trim(description),
            RecipientName = TextUtil.Trim(recipientName), Shelf = TextUtil.Trim(shelf), ReceivedAt = clock.UtcNow
        };
        db.Set<Parcel>().Add(p);
        await db.SaveChangesAsync(ct);
        var users = await residents.UserIdsOfApartmentsAsync([apartmentId], ct);
        await notify.NotifyAsync(users, "Bạn có bưu phẩm tại quầy", $"{p.Carrier ?? "Bưu phẩm"}{(p.Description is null ? "" : $" — {p.Description}")}. Vui lòng ra quầy lễ tân nhận.",
            $"app://parcel/{p.Id}", "security", ct: ct);
        return p.Id;
    }

    public async Task<PagedResult<ParcelView>> ParcelsAsync(ParcelStatus? status, string? search, int page, int pageSize = 30, CancellationToken ct = default)
    {
        me.Require(Permissions.SecurityDesk);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var q = db.Set<Parcel>().AsNoTracking().Where(p => p.ProjectId == pid).InScope(db, me, p => p.ApartmentId);
        if (status is { } s) q = q.Where(p => p.Status == s);
        if (!string.IsNullOrWhiteSpace(search)) { var t = $"%{search.Trim()}%"; q = q.Where(p => EF.Functions.ILike(p.Apartment!.Code, t) || (p.TrackingNo != null && EF.Functions.ILike(p.TrackingNo, t))); }
        return await ParcelViews(q.OrderBy(p => p.Status).ThenByDescending(p => p.ReceivedAt)).ToPagedAsync(page, pageSize, ct);
    }

    public async Task HandOverParcelAsync(Guid id, string pickedUpBy, bool returned = false, CancellationToken ct = default)
    {
        me.Require(Permissions.SecurityDesk);
        if (string.IsNullOrWhiteSpace(pickedUpBy)) throw new ValidationException(returned ? "Nhập ghi chú hoàn trả." : "Nhập tên người nhận.");
        await using var db = dbf.Create();
        var p = await db.Set<Parcel>().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("bưu phẩm");
        if (p.ProjectId != me.RequireProject()) throw new ForbiddenException();
        await db.EnsureApartmentAsync(me, p.ApartmentId, ct);
        if (p.Status != ParcelStatus.Received) throw new AppException("Bưu phẩm đã được xử lý.");
        p.Status = returned ? ParcelStatus.Returned : ParcelStatus.PickedUp; p.PickedUpAt = clock.UtcNow; p.PickedUpBy = pickedUpBy.Trim();
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<ParcelView>> MyParcelsAsync(Guid apartmentId, CancellationToken ct = default)
    {
        if (!(await residents.MyApartmentIdsAsync(ct)).Contains(apartmentId)) throw new ForbiddenException();
        var since = clock.UtcNow.AddDays(-30);
        await using var db = dbf.Create();
        return await ParcelViews(db.Set<Parcel>().AsNoTracking().Where(p => p.ApartmentId == apartmentId && (p.Status == ParcelStatus.Received || p.ReceivedAt >= since))
            .OrderBy(p => p.Status).ThenByDescending(p => p.ReceivedAt)).Take(50).ToListAsync(ct);
    }
}

/// <summary>Hết ngày: khách đăng ký không đến chuyển "Hết hạn".</summary>
internal sealed class ExpireVisitsJob(IAppDbFactory dbf, IClock clock) : IScheduledJob
{
    public string Name => "Hết hạn mã khách";
    public TimeSpan Interval => TimeSpan.FromHours(1);

    public async Task RunAsync(CancellationToken ct)
    {
        var today = clock.Today;
        await using var db = dbf.Create();
        await db.Set<Visit>().Where(v => (v.Status == VisitStatus.Registered || (v.Status == VisitStatus.CheckedOut && v.ValidUntil != null)) && (v.ValidUntil ?? v.VisitDate) < today)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.Status, VisitStatus.Expired), ct);
    }
}

internal sealed class SecurityDashboard(IAppDbFactory dbf, IClock clock, ICurrentUser me) : IDashboardContributor
{
    public async Task<IEnumerable<DashboardItem>> GetAsync(Guid projectId, CancellationToken ct)
    {
        var today = clock.Today;
        await using var db = dbf.Create();
        var inside = await db.Set<Visit>().InScope(db, me, v => v.ApartmentId).CountAsync(v => v.ProjectId == projectId && v.Status == VisitStatus.CheckedIn, ct);
        var expected = await db.Set<Visit>().InScope(db, me, v => v.ApartmentId).CountAsync(v => v.ProjectId == projectId && v.Status == VisitStatus.Registered && v.VisitDate <= today && (v.ValidUntil ?? v.VisitDate) >= today, ct);
        var parcels = await db.Set<Parcel>().InScope(db, me, p => p.ApartmentId).CountAsync(p => p.ProjectId == projectId && p.Status == ParcelStatus.Received, ct);
        return
        [
            new("security", "Khách đăng ký hôm nay", expected, "/security/visits"),
            new("security", "Khách đang trong toà", inside, "/security/visits?status=CheckedIn"),
            new("security", "Bưu phẩm chờ cư dân nhận", parcels, "/security/parcels"),
        ];
    }
}

public static class SecurityModule
{
    public static IServiceCollection AddSecurityModule(this IServiceCollection s)
    {
        s.AddScoped<SecurityService>();
        s.AddScoped<IScheduledJob, ExpireVisitsJob>();
        s.AddScoped<IDashboardContributor, SecurityDashboard>();
        return s;
    }
}
