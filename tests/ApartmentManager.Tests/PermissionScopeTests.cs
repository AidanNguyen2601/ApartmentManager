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

/// <summary>Phân quyền chi tiết: quyền riêng từng người, vùng dữ liệu theo toà, dữ liệu mẫu bổ sung.</summary>
[Collection("db")]
public class PermissionScopeTests(DbFixture fx)
{
    private async Task<Dictionary<Guid, string>> BuildingOfApartmentsAsync()
    {
        await using var db = fx.Get<IAppDbFactory>().Create();
        return await db.Set<Apartment>().Select(a => new { a.Id, a.Building!.Code }).ToDictionaryAsync(x => x.Id, x => x.Code);
    }

    [Fact]
    public void Quyen_hieu_luc_la_vai_tro_cong_cap_them_tru_chan()
    {
        var eff = AuthService.EffectivePermissions(
            [Permissions.BillingView, Permissions.BillingManage, Permissions.BillingCollect],
            [Permissions.ResidentView, "khong.ton.tai"],
            [Permissions.BillingManage]);
        Assert.Equal([Permissions.BillingCollect, Permissions.BillingView, Permissions.ResidentView], eff);
    }

    [Fact]
    public async Task Bao_ve_toa_B_chi_thay_du_lieu_toa_B()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        var bld = await BuildingOfApartmentsAsync();
        await fx.As("baove2");
        Assert.NotNull(fx.User.BuildingScope);
        Assert.Single(fx.User.BuildingScope!);

        var security = fx.Get<SecurityService>();
        var visits = await security.VisitsAsync(null, null, null, 1, 200);
        Assert.NotEmpty(visits.Items);
        Assert.All(visits.Items, v => Assert.Equal("B", bld[v.ApartmentId]));
        var parcels = await security.ParcelsAsync(null, null, 1, 200);
        Assert.All(parcels.Items, p => Assert.Equal("B", bld[p.ApartmentId]));

        // Khách của toà A: không tra được mã, không cho vào được (kể cả biết Id)
        await fx.As("baove");
        var all = await fx.Get<SecurityService>().VisitsAsync(null, VisitStatus.Registered, null, 1, 200);
        var visitA = all.Items.FirstOrDefault(v => bld[v.ApartmentId] == "A");
        Assert.NotNull(visitA);
        await fx.As("baove2");
        Assert.Null(await fx.Get<SecurityService>().FindByCodeAsync(visitA.AccessCode));
        await Assert.ThrowsAsync<ForbiddenException>(() => fx.Get<SecurityService>().CheckInAsync(visitA.Id));
    }

    [Fact]
    public async Task Gioi_han_toa_ap_dung_cho_can_ho_cu_dan_hoa_don_phan_anh()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        var bld = await BuildingOfApartmentsAsync();
        // Giả lập kế toán chỉ phụ trách toà A (cùng cơ chế với tài khoản được phân công toà)
        await fx.As("truongbql");
        await using (var db = fx.Get<IAppDbFactory>().Create())
            fx.User.BuildingScope = [await db.Set<Building>().Where(b => b.Code == "A" && b.ProjectId == fx.User.ProjectId).Select(b => b.Id).SingleAsync()];

        var apts = await fx.Get<ProjectService>().ApartmentsAsync(null, null, null, 1, 200);
        Assert.All(apts.Items, a => Assert.Equal("A", bld[a.Id]));
        Assert.Single(await fx.Get<ProjectService>().BuildingsAsync());

        var invoices = await fx.Get<BillingService>().InvoicesAsync(null, null, null, null, false, 1, 200);
        Assert.NotEmpty(invoices.Items);
        Assert.All(invoices.Items, i => Assert.Equal("A", bld[i.ApartmentId]));
        Assert.All(await fx.Get<BillingService>().DebtsAsync(null), d => Assert.Equal("A", bld[d.ApartmentId]));

        var tickets = await fx.Get<TicketService>().ListAsync(null, false, false, false, null, null, 1, 200);
        Assert.All(tickets.Items.Where(t => t.ApartmentCode is not null), t => Assert.StartsWith("A-", t.ApartmentCode));

        var vehicles = await fx.Get<ResidentService>().VehiclesAsync(null, null, null, null, 1, 200);
        Assert.All(vehicles.Items, v => Assert.Equal("A", bld[v.ApartmentId]));

        // Mở căn / hoá đơn toà B theo Id: bị chặn; thao tác cả dự án (lập hoá đơn) cũng bị chặn
        var aptB = bld.First(x => x.Value == "B").Key;
        await Assert.ThrowsAsync<ForbiddenException>(() => fx.Get<ProjectService>().GetApartmentAsync(aptB));
        await Assert.ThrowsAsync<ForbiddenException>(() => fx.Get<ResidentService>().MembersOfApartmentAsync(aptB));
        var period = Period.Of(DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)));
        await Assert.ThrowsAsync<ForbiddenException>(() => fx.Get<BillingService>().GenerateAsync(period));
    }

    [Fact]
    public async Task Quyen_rieng_tung_nguoi_cap_them_va_chan()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        // Thu ngân: vai trò Kế toán nhưng bị chặn lập hoá đơn & ghi chỉ số
        await fx.As("thungan");
        Assert.True(fx.User.HasPermission(Permissions.BillingCollect));
        Assert.False(fx.User.HasPermission(Permissions.BillingManage));
        var period = Period.Of(DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)));
        await Assert.ThrowsAsync<ForbiddenException>(() => fx.Get<BillingService>().MeterSheetAsync(period, MeterKind.Water, null));

        // Trưởng ca bảo vệ: vai trò Bảo vệ, được cấp thêm quyền xem cư dân
        await fx.As("truongca");
        Assert.True(fx.User.HasPermission(Permissions.ResidentView));
        Assert.NotEmpty((await fx.Get<ResidentService>().ListAsync(null, null, 1)).Items);

        // Tìm nhân viên theo quyền (gửi thông báo) cũng tính quyền riêng
        var srr = await fx.ProjectIdAsync("SRR");
        var dir = fx.Get<IDirectory>();
        await using var db = fx.Get<IAppDbFactory>().Create();
        var thungan = await db.Set<AppUser>().Where(u => u.UserName == "thungan").Select(u => u.Id).SingleAsync();
        var truongca = await db.Set<AppUser>().Where(u => u.UserName == "truongca").Select(u => u.Id).SingleAsync();
        Assert.DoesNotContain(thungan, await dir.StaffWithPermissionAsync(srr, Permissions.BillingManage));
        Assert.Contains(thungan, await dir.StaffWithPermissionAsync(srr, Permissions.BillingCollect));
        Assert.Contains(truongca, await dir.StaffWithPermissionAsync(srr, Permissions.ResidentView));
    }

    [Fact]
    public async Task Luu_quyen_rieng_va_toa_khi_sua_nhan_vien()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        await fx.As("admin");
        var svc = fx.Get<UserAdminService>();
        await using var db = fx.Get<IAppDbFactory>().Create();
        var id = await db.Set<AppUser>().Where(u => u.UserName == "kythuat2").Select(u => u.Id).SingleAsync();
        var gpkBuilding = await db.Set<Building>().Where(b => b.Code == "C").Select(b => b.Id).SingleAsync();
        var srrB = await db.Set<Building>().Where(b => b.Code == "B").Select(b => b.Id).SingleAsync();
        var stamp = await db.Set<AppUser>().Where(u => u.Id == id).Select(u => u.SecurityStamp).SingleAsync();

        var m = await svc.GetAsync(id);
        m.BuildingIds = [gpkBuilding]; // kythuat2 không được phân công Green Park
        await Assert.ThrowsAsync<ValidationException>(() => svc.SaveAsync(m));

        m.BuildingIds = [srrB];
        m.ExtraPermissions = [Permissions.SecurityDesk, Permissions.TicketView];
        m.DeniedPermissions = [Permissions.TicketView];              // vừa cấp vừa chặn → chặn thắng
        await svc.SaveAsync(m);
        var back = await svc.GetAsync(id);
        Assert.Equal([srrB], back.BuildingIds);
        Assert.Equal([Permissions.SecurityDesk], back.ExtraPermissions);
        Assert.Equal([Permissions.TicketView], back.DeniedPermissions);
        await using var db2 = fx.Get<IAppDbFactory>().Create();
        Assert.True(await db2.Set<AppUser>().Where(u => u.Id == id).Select(u => u.SecurityStamp).SingleAsync() > stamp); // buộc đăng nhập lại

        var session = (await fx.Get<AuthService>().GetSessionAsync(id))!;
        Assert.Contains(Permissions.SecurityDesk, session.Permissions);
        Assert.DoesNotContain(Permissions.TicketView, session.Permissions);
        Assert.Equal([srrB], session.BuildingScope(await fx.ProjectIdAsync("SRR")));

        // trả lại như cũ cho các test khác
        back.BuildingIds = []; back.ExtraPermissions = []; back.DeniedPermissions = [];
        await svc.SaveAsync(back);
    }

    [Fact]
    public async Task Du_lieu_mau_day_du_cac_phan_he()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        await using var db = fx.Get<IAppDbFactory>().Create();
        var srr = await fx.ProjectIdAsync("SRR");
        var gpk = await fx.ProjectIdAsync("GPK");
        Assert.True(await db.Set<BillingPeriod>().CountAsync(p => p.ProjectId == srr) >= 6, "6 kỳ phí");
        foreach (var p in new[] { srr, gpk })
        {
            Assert.True(await db.Set<Ticket>().CountAsync(t => t.ProjectId == p) >= 14);
            Assert.True(await db.Set<Visit>().CountAsync(v => v.ProjectId == p) >= 30);
            Assert.True(await db.Set<Parcel>().CountAsync(v => v.ProjectId == p) >= 20);
            Assert.True(await db.Set<Notice>().CountAsync(n => n.ProjectId == p) >= 4);
        }
        Assert.True(await db.Set<TicketComment>().CountAsync() > 30);
        Assert.True(await db.Set<NoticeRead>().CountAsync() > 10);
        Assert.True(await db.Set<Payment>().AnyAsync(p => p.Status == PaymentStatus.Rejected));
        Assert.True(await db.Set<Invoice>().AnyAsync(i => i.Status == InvoiceStatus.Partial));
    }
}
