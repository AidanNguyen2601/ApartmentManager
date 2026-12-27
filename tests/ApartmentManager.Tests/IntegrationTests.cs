using ApartmentManager.Modules.Amenities;
using ApartmentManager.Modules.Billing;
using ApartmentManager.Modules.Core.Application;
using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.Modules.Helpdesk;
using ApartmentManager.Modules.Notices;
using ApartmentManager.Modules.Residents;
using ApartmentManager.Modules.Security;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace ApartmentManager.Tests;

/// <summary>Chạy trên PostgreSQL thật (biến APARTMENT_TEST_DB). Không có PostgreSQL thì bỏ qua.</summary>
[Collection("db")]
public class IntegrationTests(DbFixture fx)
{
    private const string DemoResident = "0901234567";

    private async Task<Guid> DemoApartmentAsync()
    {
        await fx.As(DemoResident);
        return (await fx.Get<ResidentService>().MyApartmentsAsync()).Single().ApartmentId;
    }

    [Fact]
    public async Task Du_lieu_mau_va_phan_quyen_du_an()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        await fx.As("admin");
        Assert.Equal(2, (await fx.Get<ProjectService>().MyProjectsAsync()).Count);

        await fx.As("cskh");
        Assert.Single(await fx.Get<ProjectService>().MyProjectsAsync());
        var occ = await fx.Get<ProjectService>().OccupancyAsync();
        Assert.True(occ.Occupied + occ.Rented > 0);

        // CSKH chỉ được phân công dự án SRR: chuyển sang GPK bị chặn
        fx.User.ProjectId = await fx.ProjectIdAsync("GPK");
        await Assert.ThrowsAsync<ForbiddenException>(() => fx.Get<ResidentService>().ListAsync(null, null, 1));
    }

    [Fact]
    public async Task Dang_nhap_sai_loai_tai_khoan_bi_tu_choi()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        var auth = fx.Get<AuthService>();
        await Assert.ThrowsAsync<AppException>(() => auth.LoginAsync(DemoResident, "Demo@2026", UserKind.Staff));
        await Assert.ThrowsAsync<AppException>(() => auth.LoginAsync("ketoan", "Demo@2026", UserKind.Resident));
        var ok = await auth.LoginAsync(DemoResident, "Demo@2026", UserKind.Resident);
        Assert.Equal(UserKind.Resident, ok.Kind);
        Assert.Empty(ok.Permissions);
    }

    [Fact]
    public async Task Lap_phat_hanh_hoa_don_VietQR_va_xac_nhan_chuyen_khoan()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        var aptId = await DemoApartmentAsync();
        var period = Period.Of(DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)));

        await fx.As("ketoan");
        var billing = fx.Get<BillingService>();
        // bảo đảm căn demo có chỉ số nước kỳ này
        var sheet = await billing.MeterSheetAsync(period, MeterKind.Water, null);
        var row = sheet.Single(r => r.ApartmentId == aptId);
        await billing.SaveReadingsAsync(period, MeterKind.Water, [row with { CurrentIndex = row.PreviousIndex + 25 }]);

        var gen = await billing.GenerateAsync(period);
        Assert.True(gen.Invoices > 10);
        var list = await billing.InvoicesAsync(period, null, null, null, false, 1, 200, aptId);
        var inv = await billing.GetInvoiceAsync(list.Items.Single().Id);
        Assert.Contains(inv.Lines, l => l.FeeCode == FeeCodes.Management);
        Assert.Equal(3, inv.Lines.Count(l => l.FeeCode == FeeCodes.Water));       // 25 m³ = 3 bậc
        Assert.Contains(inv.Lines, l => l.FeeCode.StartsWith("PARKING_"));
        Assert.Equal(inv.Lines.Sum(l => l.Amount), inv.Total);

        // chưa phát hành: cư dân không thấy
        await fx.As(DemoResident);
        Assert.DoesNotContain(await fx.Get<BillingService>().MyInvoicesAsync(aptId), i => i.Id == inv.Id);

        // Tách quyền: kế toán lập nháp nhưng không phát hành; Trưởng BQL phát hành
        await fx.As("ketoan");
        await Assert.ThrowsAsync<ForbiddenException>(() => fx.Get<BillingService>().IssueAsync(period));
        await fx.As("truongbql");
        Assert.True(await fx.Get<BillingService>().IssueAsync(period) > 0);
        await fx.As("ketoan");
        await Assert.ThrowsAsync<AppException>(() => fx.Get<BillingService>().GenerateAsync(period)); // đã phát hành thì không lập lại

        await fx.As(DemoResident);
        var rb = fx.Get<BillingService>();
        Assert.Contains(await rb.MyInvoicesAsync(aptId), i => i.Id == inv.Id);
        var qr = await rb.PaymentQrAsync(inv.Id);
        Assert.NotNull(qr);
        Assert.Equal(inv.Total, qr.Amount);
        Assert.Contains(inv.PaymentRef, qr.Payload);
        Assert.Equal(VietQr.Crc16(qr.Payload[..^4]).ToString("X4"), qr.Payload[^4..]);
        var paymentId = await rb.ReportTransferAsync(inv.Id, inv.Total, "FT123", null);
        await Assert.ThrowsAsync<ValidationException>(() => rb.ReportTransferAsync(inv.Id, 1000, null, null)); // đã có khoản chờ

        await fx.As("ketoan");
        await fx.Get<BillingService>().ConfirmPaymentAsync(paymentId, "FT123456");
        var after = await fx.Get<BillingService>().GetInvoiceAsync(inv.Id);
        Assert.Equal(InvoiceStatus.Paid, after.Status);
        Assert.Equal(0, after.Remaining);
        Assert.Null(await fx.Get<BillingService>().PaymentQrAsync(inv.Id));
    }

    [Fact]
    public async Task Cu_dan_khong_xem_duoc_hoa_don_can_khac()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        var mine = await DemoApartmentAsync();
        Guid other;
        await using (var db = fx.Get<IAppDbFactory>().Create())
            other = await db.Set<Invoice>().Where(i => i.ApartmentId != mine && i.IsPublished).Select(i => i.Id).FirstAsync();
        await fx.As(DemoResident);
        await Assert.ThrowsAsync<NotFoundException>(() => fx.Get<BillingService>().GetInvoiceAsync(other));
        await Assert.ThrowsAsync<ForbiddenException>(() => fx.Get<BillingService>().MyInvoicesAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Phan_anh_tu_app_den_khi_dong()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        var aptId = await DemoApartmentAsync();
        var tickets = fx.Get<TicketService>();
        var id = await tickets.CreateAsync(new NewTicket(aptId, null, "Ổ cắm phòng ngủ bị cháy", "Ổ cắm cạnh giường có mùi khét.", null, TicketPriority.Urgent, TicketChannel.App, null, null));
        var t = (await tickets.GetAsync(id)).Ticket;
        Assert.Equal(TicketPriority.High, t.Priority); // cư dân không tự đặt Khẩn cấp
        Assert.StartsWith("PA-SRR-", t.Code);

        var kythuat = await fx.As("kythuat");
        await fx.As("truongbql");
        await fx.Get<TicketService>().AssignAsync(id, kythuat, TicketPriority.Urgent);

        await fx.As("kythuat");
        await fx.Get<TicketService>().ChangeStatusAsync(id, TicketStatus.InProgress, null);
        await Assert.ThrowsAsync<ValidationException>(() => fx.Get<TicketService>().ChangeStatusAsync(id, TicketStatus.Resolved, null));
        await fx.Get<TicketService>().ChangeStatusAsync(id, TicketStatus.Resolved, "Đã thay ổ cắm mới.");

        await fx.As(DemoResident);
        await fx.Get<TicketService>().AddCommentAsync(id, "Cảm ơn BQL!", isInternal: true); // cư dân không tạo được ghi chú nội bộ
        await fx.Get<TicketService>().RateAsync(id, 5, "Nhanh");
        var d = await fx.Get<TicketService>().GetAsync(id);
        Assert.Equal(TicketStatus.Closed, d.Ticket.Status);
        Assert.DoesNotContain(d.Comments, c => c.IsInternal);
    }

    [Fact]
    public async Task Dat_tien_ich_khong_trung_gio()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        var aptId = await DemoApartmentAsync();
        var svc = fx.Get<AmenityService>();
        var tennis = (await svc.ListAsync(aptId)).Single(a => a.Name == "Sân tennis");
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(2);
        await svc.BookAsync(new NewBooking(tennis.Id, aptId, date, new TimeOnly(8, 0), 1, 2, null));
        Assert.False((await svc.SlotsAsync(tennis.Id, date, aptId)).Single(s => s.Start == new TimeOnly(8, 0)).Available);

        await fx.As("cskh");
        var other = (await fx.Get<ProjectService>().ApartmentOptionsAsync()).First(a => a.Id != aptId).Id;
        await Assert.ThrowsAsync<ValidationException>(() => fx.Get<AmenityService>().BookAsync(new NewBooking(tennis.Id, other, date, new TimeOnly(8, 0), 1, 1, null)));

        // ràng buộc EXCLUDE ở database chặn cả khi ghi thẳng
        await using var db = fx.Get<IAppDbFactory>().Create();
        var start = VnTime.ToUtc(date, new TimeOnly(8, 0));
        var b = await db.Set<Booking>().AsNoTracking().FirstAsync(x => x.AmenityId == tennis.Id && x.StartAt == start && x.Status == BookingStatus.Approved);
        db.Set<Booking>().Add(new Booking { ProjectId = b.ProjectId, AmenityId = b.AmenityId, ApartmentId = other, StartAt = b.StartAt.AddMinutes(30), EndAt = b.EndAt.AddMinutes(30), Status = BookingStatus.Pending });
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal("23P01", (ex.InnerException as Npgsql.PostgresException)?.SqlState);
    }

    [Fact]
    public async Task Khach_dang_ky_tren_app_bao_ve_cho_vao()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        var aptId = await DemoApartmentAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var v = await fx.Get<SecurityService>().RegisterAsync(new NewVisit(aptId, "Lê Văn Khách", "0988000111", 1, null, null, null, today, null, "079099998888"));
        Assert.Equal(6, v.AccessCode.Length);

        await fx.As("baove");
        var sec = fx.Get<SecurityService>();
        var found = await sec.FindByCodeAsync(v.AccessCode.ToLowerInvariant());
        Assert.NotNull(found);
        Assert.Equal("8888", found.IdLast4);
        await sec.CheckInAsync(found.Id);
        await Assert.ThrowsAsync<AppException>(() => sec.CheckInAsync(found.Id));
        await sec.CheckOutAsync(found.Id);
    }

    [Fact]
    public async Task Thong_bao_theo_toa_va_xac_nhan_da_doc()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        var aptId = await DemoApartmentAsync();
        await fx.As("cskh");
        var svc = fx.Get<NoticeService>();
        var id = await svc.SaveAsync(new NoticeEdit(Guid.Empty, "Kiểm tra PCCC", "BQL kiểm tra bình chữa cháy từng tầng.", null, [], false, true, null));
        // CSKH soạn, Trưởng BQL đăng (quyền notice.publish)
        await Assert.ThrowsAsync<ForbiddenException>(() => svc.PublishAsync(id));
        await fx.As("truongbql");
        Assert.True(await fx.Get<NoticeService>().PublishAsync(id) > 0);

        await fx.As(DemoResident);
        var rs = fx.Get<NoticeService>();
        var n = (await rs.ForResidentAsync(aptId)).Single(x => x.Id == id);
        Assert.False(n.Read);
        await rs.MarkReadAsync(aptId, id, acknowledge: true);
        Assert.True((await rs.ForResidentAsync(aptId)).Single(x => x.Id == id).Acknowledged);

        await fx.As("cskh");
        Assert.Equal(1, (await fx.Get<NoticeService>().ReachAsync(id)).Acks);
    }

    [Fact]
    public async Task Cap_tai_khoan_app_cho_cu_dan()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        await fx.As("cskh");
        var svc = fx.Get<ResidentService>();
        var noApp = (await svc.ListAsync(null, null, 1, 200)).Items.First(r => !r.HasAppAccount && r.Phone is not null && r.Apartments != "");
        var (user, pwd) = await svc.CreateAppAccountAsync(noApp.Id);
        Assert.Equal(noApp.Phone, user);
        var session = await fx.Get<AuthService>().LoginAsync(user, pwd, UserKind.Resident);
        Assert.True(session.MustChangePassword);
    }
}
