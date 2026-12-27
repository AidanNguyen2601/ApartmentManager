using ApartmentManager.Modules.Core.Application;
using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApartmentManager.Modules.Amenities;

/// <summary>Tiện ích đặt chỗ theo khung giờ: BBQ, sân tennis, phòng sinh hoạt cộng đồng... Mỗi khung giờ chỉ một lượt đặt.</summary>
public class Amenity : Entity
{
    public Guid ProjectId { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? Location { get; set; }
    public TimeOnly OpenTime { get; set; } = new(6, 0);
    public TimeOnly CloseTime { get; set; } = new(22, 0);
    public int SlotMinutes { get; set; } = 60;
    public int MaxSlotsPerBooking { get; set; } = 2;
    public decimal FeePerSlot { get; set; }
    public decimal Deposit { get; set; }
    public bool RequiresApproval { get; set; }
    public int MaxAdvanceDays { get; set; } = 14;
    /// <summary>Mỗi căn tối đa bao nhiêu lượt đang chờ / sắp tới.</summary>
    public int MaxActivePerApartment { get; set; } = 2;
    public string? Rules { get; set; }
    public bool IsActive { get; set; } = true;
}

public enum BookingStatus { Pending = 0, Approved = 1, Rejected = 2, Cancelled = 3 }

public class Booking : Entity
{
    public Guid ProjectId { get; set; }
    public Guid AmenityId { get; set; }
    public Amenity? Amenity { get; set; }
    public Guid ApartmentId { get; set; }
    public Apartment? Apartment { get; set; }
    public Guid? BookedByUserId { get; set; }
    public DateTime StartAt { get; set; }      // UTC
    public DateTime EndAt { get; set; }        // UTC
    public int Guests { get; set; }
    public decimal Fee { get; set; }
    public BookingStatus Status { get; set; }
    public string? Note { get; set; }
    public string? RejectReason { get; set; }
}

public static class AmenitiesModel
{
    /// <summary>Ràng buộc chống đặt trùng giờ ở mức database (cần extension btree_gist) — chạy trong migration.</summary>
    public const string ExclusionSql =
        "ALTER TABLE amenity.bookings ADD CONSTRAINT ex_bookings_no_overlap EXCLUDE USING gist " +
        "(amenity_id WITH =, tstzrange(start_at, end_at, '[)') WITH &&) WHERE (status IN (0, 1));";

    public static void Configure(ModelBuilder mb)
    {
        mb.Entity<Amenity>(e =>
        {
            e.ToTable("amenities", "amenity");
            e.HasIndex(x => x.ProjectId);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.FeePerSlot).HasPrecision(14, 0);
            e.Property(x => x.Deposit).HasPrecision(14, 0);
            e.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<Booking>(e =>
        {
            e.ToTable("bookings", "amenity");
            e.HasIndex(x => new { x.AmenityId, x.StartAt });
            e.HasIndex(x => new { x.ProjectId, x.Status });
            e.HasIndex(x => x.ApartmentId);
            e.Property(x => x.Fee).HasPrecision(14, 0);
            e.HasOne(x => x.Amenity).WithMany().HasForeignKey(x => x.AmenityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Apartment).WithMany().HasForeignKey(x => x.ApartmentId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

public static class VnTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(7);
    public static DateTime ToUtc(DateOnly d, TimeOnly t) => DateTime.SpecifyKind(d.ToDateTime(t) - Offset, DateTimeKind.Utc);
    public static DateTime ToLocal(DateTime utc) => DateTime.SpecifyKind(utc + Offset, DateTimeKind.Unspecified);
}

public sealed record AmenityView(Guid Id, string Name, string? Description, string? Location, TimeOnly OpenTime, TimeOnly CloseTime, int SlotMinutes,
    int MaxSlotsPerBooking, decimal FeePerSlot, decimal Deposit, bool RequiresApproval, int MaxAdvanceDays, int MaxActivePerApartment, string? Rules, bool IsActive);
public sealed record SlotView(TimeOnly Start, TimeOnly End, bool Available, bool Past);
public sealed record BookingView(Guid Id, Guid AmenityId, string AmenityName, Guid ApartmentId, string ApartmentCode, DateTime StartLocal, DateTime EndLocal,
    int Guests, decimal Fee, BookingStatus Status, string? Note, string? RejectReason, string? BookedByName, DateTime CreatedAt);
public sealed record NewBooking(Guid AmenityId, Guid ApartmentId, DateOnly Date, TimeOnly Start, int Slots, int Guests, string? Note);

public sealed class AmenityService(IAppDbFactory dbf, ICurrentUser me, IClock clock, INotificationService notify, IResidentAccess residents, IDirectory directory)
{
    public static string StatusName(BookingStatus s) => s switch
    {
        BookingStatus.Pending => "Chờ duyệt", BookingStatus.Approved => "Đã xác nhận", BookingStatus.Rejected => "Từ chối", _ => "Đã huỷ"
    };

    private static AmenityView ToView(Amenity a) => new(a.Id, a.Name, a.Description, a.Location, a.OpenTime, a.CloseTime, a.SlotMinutes, a.MaxSlotsPerBooking,
        a.FeePerSlot, a.Deposit, a.RequiresApproval, a.MaxAdvanceDays, a.MaxActivePerApartment, a.Rules, a.IsActive);

    private async Task<Guid> ProjectForReadAsync(IAppDb db, Guid? apartmentId, CancellationToken ct)
    {
        if (!me.IsResident) return me.RequireProject();
        if (apartmentId is not { } a || !(await residents.MyApartmentIdsAsync(ct)).Contains(a)) throw new ForbiddenException();
        return await db.Set<Apartment>().Where(x => x.Id == a).Select(x => x.ProjectId).FirstAsync(ct);
    }

    public async Task<List<AmenityView>> ListAsync(Guid? apartmentId = null, bool includeInactive = false, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        var pid = await ProjectForReadAsync(db, apartmentId, ct);
        var q = db.Set<Amenity>().AsNoTracking().Where(a => a.ProjectId == pid);
        if (!includeInactive || me.IsResident) q = q.Where(a => a.IsActive);
        return (await q.OrderBy(a => a.Name).ToListAsync(ct)).Select(ToView).ToList();
    }

    public async Task<Guid> SaveAsync(AmenityView m, CancellationToken ct = default)
    {
        me.Require(Permissions.AmenityManage);
        var pid = me.RequireProject();
        new Guard().NotEmpty(m.Name, "Name", "Tên tiện ích")
            .Require(m.CloseTime > m.OpenTime, "CloseTime", "Giờ đóng cửa phải sau giờ mở cửa.")
            .Require(m.SlotMinutes is >= 15 and <= 480 && m.SlotMinutes % 15 == 0, "SlotMinutes", "Khung giờ 15–480 phút, bội số của 15.")
            .Require((m.CloseTime - m.OpenTime).TotalMinutes >= m.SlotMinutes, "SlotMinutes", "Khung giờ dài hơn thời gian mở cửa.")
            .Require(m.MaxSlotsPerBooking is >= 1 and <= 12, "MaxSlotsPerBooking", "Số khung tối đa mỗi lượt 1–12.")
            .Require(m.FeePerSlot >= 0 && m.Deposit >= 0, "FeePerSlot", "Phí không được âm.")
            .Require(m.MaxAdvanceDays is >= 1 and <= 90, "MaxAdvanceDays", "Đặt trước tối đa 1–90 ngày.")
            .Require(m.MaxActivePerApartment is >= 1 and <= 10, "MaxActivePerApartment", "Số lượt đặt đồng thời 1–10.")
            .ThrowIfInvalid();
        await using var db = dbf.Create();
        var e = await db.Set<Amenity>().FirstOrDefaultAsync(x => x.Id == m.Id && x.ProjectId == pid, ct);
        if (e is null) { e = new Amenity { ProjectId = pid }; db.Set<Amenity>().Add(e); }
        e.Name = m.Name.Trim(); e.Description = TextUtil.Trim(m.Description); e.Location = TextUtil.Trim(m.Location); e.OpenTime = m.OpenTime; e.CloseTime = m.CloseTime;
        e.SlotMinutes = m.SlotMinutes; e.MaxSlotsPerBooking = m.MaxSlotsPerBooking; e.FeePerSlot = m.FeePerSlot; e.Deposit = m.Deposit;
        e.RequiresApproval = m.RequiresApproval; e.MaxAdvanceDays = m.MaxAdvanceDays; e.MaxActivePerApartment = m.MaxActivePerApartment; e.Rules = TextUtil.Trim(m.Rules); e.IsActive = m.IsActive;
        await db.SaveChangesAsync(ct);
        return e.Id;
    }

    /// <summary>Lịch trống của một tiện ích trong ngày (giờ Việt Nam).</summary>
    public async Task<List<SlotView>> SlotsAsync(Guid amenityId, DateOnly date, Guid? apartmentId = null, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        var pid = await ProjectForReadAsync(db, apartmentId, ct);
        var a = await db.Set<Amenity>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == amenityId && x.ProjectId == pid, ct) ?? throw new NotFoundException("tiện ích");
        var dayStart = VnTime.ToUtc(date, TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);
        var busy = await db.Set<Booking>().AsNoTracking()
            .Where(b => b.AmenityId == amenityId && (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Approved) && b.StartAt < dayEnd && b.EndAt > dayStart)
            .Select(b => new { b.StartAt, b.EndAt }).ToListAsync(ct);
        var now = clock.UtcNow;
        var result = new List<SlotView>();
        var open = (int)a.OpenTime.ToTimeSpan().TotalMinutes; var close = (int)a.CloseTime.ToTimeSpan().TotalMinutes;
        for (var m = open; m + a.SlotMinutes <= close; m += a.SlotMinutes)
        {
            var t = TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(m));
            var s = VnTime.ToUtc(date, t); var e = s.AddMinutes(a.SlotMinutes);
            result.Add(new SlotView(t, t.AddMinutes(a.SlotMinutes), !busy.Any(b => b.StartAt < e && b.EndAt > s), s <= now));
        }
        return result;
    }

    public async Task<Guid> BookAsync(NewBooking m, CancellationToken ct = default)
    {
        var uid = me.RequireUserId();
        await using var db = dbf.Create();
        Guid pid;
        if (me.IsResident)
        {
            if (!(await residents.MyApartmentIdsAsync(ct)).Contains(m.ApartmentId)) throw new ForbiddenException();
            pid = await db.Set<Apartment>().Where(x => x.Id == m.ApartmentId).Select(x => x.ProjectId).FirstAsync(ct);
        }
        else
        {
            me.Require(Permissions.AmenityManage);
            pid = me.RequireProject();
            if (!await db.Set<Apartment>().AnyAsync(x => x.Id == m.ApartmentId && x.ProjectId == pid, ct)) throw new ValidationException("Căn hộ không thuộc dự án.");
            await db.EnsureApartmentAsync(me, m.ApartmentId, ct);
        }
        var a = await db.Set<Amenity>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == m.AmenityId && x.ProjectId == pid && x.IsActive, ct) ?? throw new NotFoundException("tiện ích");
        var start = VnTime.ToUtc(m.Date, m.Start);
        var end = start.AddMinutes(a.SlotMinutes * m.Slots);
        var endLocal = m.Start.AddMinutes(a.SlotMinutes * m.Slots);
        var today = clock.Today;
        new Guard()
            .Require(m.Slots >= 1 && m.Slots <= a.MaxSlotsPerBooking, "Slots", $"Mỗi lượt đặt 1–{a.MaxSlotsPerBooking} khung giờ.")
            .Require(start > clock.UtcNow, "Start", "Không đặt được khung giờ đã qua.")
            .Require(m.Date <= today.AddDays(a.MaxAdvanceDays), "Date", $"Chỉ đặt trước tối đa {a.MaxAdvanceDays} ngày.")
            .Require(m.Start >= a.OpenTime && m.Start.ToTimeSpan().TotalMinutes + a.SlotMinutes * m.Slots <= a.CloseTime.ToTimeSpan().TotalMinutes, "Start", $"Giờ hoạt động {a.OpenTime:HH\\:mm}–{a.CloseTime:HH\\:mm}.")
            .Require(((m.Start - a.OpenTime).TotalMinutes % a.SlotMinutes) == 0, "Start", "Giờ bắt đầu phải đúng khung giờ.")
            .Require(m.Guests >= 0 && m.Guests <= 200, "Guests", "Số khách không hợp lệ.")
            .ThrowIfInvalid();
        var now = clock.UtcNow;
        var active = await db.Set<Booking>().CountAsync(b => b.AmenityId == a.Id && b.ApartmentId == m.ApartmentId && b.EndAt > now
            && (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Approved), ct);
        if (active >= a.MaxActivePerApartment) throw new ValidationException($"Căn hộ đã có {active} lượt đặt {a.Name} sắp tới (tối đa {a.MaxActivePerApartment}).");
        if (await db.Set<Booking>().AnyAsync(b => b.AmenityId == a.Id && (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Approved) && b.StartAt < end && b.EndAt > start, ct))
            throw new ValidationException("Khung giờ này vừa có người đặt. Vui lòng chọn giờ khác.");
        var b = new Booking
        {
            ProjectId = pid, AmenityId = a.Id, ApartmentId = m.ApartmentId, BookedByUserId = uid, StartAt = start, EndAt = end, Guests = m.Guests,
            Fee = a.FeePerSlot * m.Slots, Note = TextUtil.Trim(m.Note),
            Status = a.RequiresApproval && me.IsResident ? BookingStatus.Pending : BookingStatus.Approved
        };
        db.Set<Booking>().Add(b);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "23P01" })
        { throw new ValidationException("Khung giờ này vừa có người đặt. Vui lòng chọn giờ khác."); }
        if (b.Status == BookingStatus.Pending)
        {
            var staff = await directory.StaffWithPermissionAsync(pid, Permissions.AmenityManage, ct);
            await notify.NotifyAsync(staff, $"Đặt {a.Name} chờ duyệt", $"{VnTime.ToLocal(start):dd/MM HH:mm}–{endLocal:HH\\:mm}", "/amenities/bookings", "amenity", ct: ct);
        }
        return b.Id;
    }

    private static IQueryable<BookingView> Views(IAppDb db, IQueryable<Booking> q) => q.Select(b => new BookingView(
        b.Id, b.AmenityId, b.Amenity!.Name, b.ApartmentId, b.Apartment!.Code, b.StartAt, b.EndAt, b.Guests, b.Fee, b.Status, b.Note, b.RejectReason,
        db.Set<AppUser>().Where(u => u.Id == b.BookedByUserId).Select(u => u.FullName).FirstOrDefault(), b.CreatedAt));

    private static BookingView Local(BookingView v) => v with { StartLocal = VnTime.ToLocal(v.StartLocal), EndLocal = VnTime.ToLocal(v.EndLocal) };

    public async Task<PagedResult<BookingView>> BookingsAsync(Guid? amenityId, BookingStatus? status, DateOnly? from, DateOnly? to, int page, int pageSize = 30, CancellationToken ct = default)
    {
        me.Require(Permissions.AmenityManage);
        var pid = me.RequireProject();
        await using var db = dbf.Create();
        var q = db.Set<Booking>().AsNoTracking().Where(b => b.ProjectId == pid).InScope(db, me, b => b.ApartmentId);
        if (amenityId is { } a) q = q.Where(b => b.AmenityId == a);
        if (status is { } s) q = q.Where(b => b.Status == s);
        if (from is { } f) { var fu = VnTime.ToUtc(f, TimeOnly.MinValue); q = q.Where(b => b.StartAt >= fu); }
        if (to is { } t) { var tu = VnTime.ToUtc(t.AddDays(1), TimeOnly.MinValue); q = q.Where(b => b.StartAt < tu); }
        var r = await Views(db, q.OrderBy(b => b.Status != BookingStatus.Pending).ThenBy(b => b.StartAt)).ToPagedAsync(page, pageSize, ct);
        return r with { Items = r.Items.Select(Local).ToList() };
    }

    public async Task<List<BookingView>> MyBookingsAsync(Guid apartmentId, CancellationToken ct = default)
    {
        if (!(await residents.MyApartmentIdsAsync(ct)).Contains(apartmentId)) throw new ForbiddenException();
        await using var db = dbf.Create();
        var since = clock.UtcNow.AddDays(-60);
        var list = await Views(db, db.Set<Booking>().AsNoTracking().Where(b => b.ApartmentId == apartmentId && b.EndAt > since).OrderByDescending(b => b.StartAt)).Take(50).ToListAsync(ct);
        return list.Select(Local).ToList();
    }

    public async Task ApproveAsync(Guid id, CancellationToken ct = default) => await DecideAsync(id, true, null, ct);
    public async Task RejectAsync(Guid id, string reason, CancellationToken ct = default) => await DecideAsync(id, false, reason, ct);

    private async Task DecideAsync(Guid id, bool approve, string? reason, CancellationToken ct)
    {
        me.Require(Permissions.AmenityApprove);
        if (!approve && string.IsNullOrWhiteSpace(reason)) throw new ValidationException("Nhập lý do từ chối.");
        await using var db = dbf.Create();
        var b = await db.Set<Booking>().Include(x => x.Amenity).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("lượt đặt");
        if (b.ProjectId != me.RequireProject()) throw new ForbiddenException();
        await db.EnsureApartmentAsync(me, b.ApartmentId, ct);
        if (b.Status != BookingStatus.Pending) throw new AppException("Lượt đặt đã được xử lý.");
        b.Status = approve ? BookingStatus.Approved : BookingStatus.Rejected;
        b.RejectReason = approve ? null : reason!.Trim();
        await db.SaveChangesAsync(ct);
        if (b.BookedByUserId is { } u)
            await notify.NotifyAsync([u], approve ? $"Đã xác nhận đặt {b.Amenity!.Name}" : $"Không duyệt đặt {b.Amenity!.Name}",
                $"{VnTime.ToLocal(b.StartAt):dd/MM/yyyy HH:mm}–{VnTime.ToLocal(b.EndAt):HH:mm}" + (approve ? "" : $": {b.RejectReason}"), $"app://booking/{b.Id}", "amenity", ct: ct);
    }

    /// <summary>Cư dân huỷ trước giờ bắt đầu ít nhất 2 tiếng; BQL huỷ bất cứ lúc nào (kèm lý do).</summary>
    public async Task CancelAsync(Guid id, string? reason, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        var b = await db.Set<Booking>().Include(x => x.Amenity).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("lượt đặt");
        if (me.IsResident)
        {
            if (!(await residents.MyApartmentIdsAsync(ct)).Contains(b.ApartmentId)) throw new NotFoundException("lượt đặt");
            if (b.StartAt < clock.UtcNow.AddHours(2)) throw new AppException("Chỉ huỷ được trước giờ sử dụng ít nhất 2 tiếng. Vui lòng liên hệ BQL.");
        }
        else
        {
            me.Require(Permissions.AmenityApprove);
            if (b.ProjectId != me.RequireProject()) throw new ForbiddenException();
            await db.EnsureApartmentAsync(me, b.ApartmentId, ct);
        }
        if (b.Status is not (BookingStatus.Pending or BookingStatus.Approved)) throw new AppException("Lượt đặt không còn hiệu lực.");
        b.Status = BookingStatus.Cancelled; b.RejectReason = TextUtil.Trim(reason);
        await db.SaveChangesAsync(ct);
        if (!me.IsResident && b.BookedByUserId is { } u)
            await notify.NotifyAsync([u], $"BQL huỷ lượt đặt {b.Amenity!.Name}", $"{VnTime.ToLocal(b.StartAt):dd/MM HH:mm}: {b.RejectReason}", $"app://booking/{b.Id}", "amenity", ct: ct);
    }
}

/// <summary>Phí tiện ích đã xác nhận, tính vào hoá đơn kỳ có ngày sử dụng.</summary>
internal sealed class AmenityCharges : IBillableSource
{
    public async Task<IReadOnlyList<BillableCharge>> GetChargesAsync(IAppDb db, Guid projectId, int period, CancellationToken ct)
    {
        var from = VnTime.ToUtc(Period.Start(period), TimeOnly.MinValue);
        var to = VnTime.ToUtc(Period.End(period).AddDays(1), TimeOnly.MinValue);
        var list = await db.Set<Booking>().AsNoTracking()
            .Where(b => b.ProjectId == projectId && b.Status == BookingStatus.Approved && b.Fee > 0 && b.StartAt >= from && b.StartAt < to)
            .Select(b => new { b.Id, b.ApartmentId, b.Fee, b.StartAt, b.EndAt, Name = b.Amenity!.Name }).ToListAsync(ct);
        return list.Select(b => new BillableCharge(b.ApartmentId, "AMENITY",
            $"{b.Name} {VnTime.ToLocal(b.StartAt):dd/MM HH:mm}–{VnTime.ToLocal(b.EndAt):HH:mm}", 1, b.Fee, b.Id.ToString())).ToList();
    }
}

internal sealed class AmenityDashboard(IAppDbFactory dbf, ICurrentUser me) : IDashboardContributor
{
    public async Task<IEnumerable<DashboardItem>> GetAsync(Guid projectId, CancellationToken ct)
    {
        await using var db = dbf.Create();
        var n = await db.Set<Booking>().InScope(db, me, b => b.ApartmentId).CountAsync(b => b.ProjectId == projectId && b.Status == BookingStatus.Pending, ct);
        return [new("amenity", "Đặt tiện ích chờ duyệt", n, "/amenities/bookings", n > 0 ? "warning" : "info")];
    }
}

public static class AmenitiesModule
{
    public static IServiceCollection AddAmenitiesModule(this IServiceCollection s)
    {
        s.AddScoped<AmenityService>();
        s.AddScoped<IBillableSource, AmenityCharges>();
        s.AddScoped<IDashboardContributor, AmenityDashboard>();
        return s;
    }
}
