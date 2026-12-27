using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.Modules.Reports;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace ApartmentManager.Tests;

/// <summary>Báo cáo chuẩn, báo cáo động SQL: chạy đúng, cô lập dự án / toà, không đọc được dữ liệu ngoài schema report, không ghi được.</summary>
[Collection("db")]
public class ReportTests(DbFixture fx)
{
    [Fact]
    public void Kiem_tra_cau_lenh_va_tham_so()
    {
        Assert.Equal("select 1", ReportEngine.Validate("select 1;"));
        Assert.Equal("select password_hash from core.users", ReportEngine.Validate("select password_hash from core.users"));
        Assert.Throws<ValidationException>(() => ReportEngine.Validate("select 1; drop table core.users"));
        Assert.Throws<ValidationException>(() => ReportEngine.Validate("update core.users set full_name = 'x'"));
        Assert.Throws<ValidationException>(() => ReportEngine.Validate("   "));
        // dấu ; trong chuỗi / chú thích không bị chặn nhầm
        Assert.Equal("select 'a;b' /* ; */", ReportEngine.Validate("select 'a;b' /* ; */"));
        Assert.Equal(["tu_ngay", "den_ky"], ReportEngine.ParamsOf("select * from x where d >= @tu_ngay and k <= @den_ky and e = 'a@tu_ky'").Select(p => p.Name));
    }

    [Fact]
    public async Task Moi_bao_cao_chuan_chay_duoc()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        await fx.As("admin");
        var svc = fx.Get<ReportService>();
        foreach (var r in StandardReports.All)
        {
            var result = await svc.RunAsync(r.Code);
            Assert.NotEmpty(result.Columns);
            Assert.True(result.Rows.Count > 0 || r.Code is "phan-anh-qua-han" or "buu-pham-ton" or "bao-tri-den-han", $"Báo cáo {r.Code} không có dữ liệu");
        }
        var revenue = await svc.RunAsync("doanh-thu-theo-ky");
        Assert.True(revenue.Rows.Count >= 5, "Doanh thu nhiều kỳ");
        Assert.Equal(ColumnKind.Money, revenue.Columns.Single(c => c.Name == "Đã thu").Kind);
        Assert.Equal(ColumnKind.Percent, revenue.Columns.Single(c => c.Name == "Tỷ lệ thu %").Kind);
    }

    [Fact]
    public async Task Cau_lenh_dong_bi_co_lap_theo_du_an_va_toa()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        await fx.As("admin", "SRR");
        var svc = fx.Get<ReportService>();
        var srr = (await svc.TestAsync("select count(*) as n from report.can_ho")).Rows[0][0];
        fx.User.ProjectId = await fx.ProjectIdAsync("GPK");
        var gpk = (await svc.TestAsync("select count(*) as n from report.can_ho")).Rows[0][0];
        Assert.NotEqual(srr, gpk);

        await fx.As("admin", "SRR");
        await using (var db = fx.Get<IAppDbFactory>().Create())
            fx.User.BuildingScope = [await db.Set<Building>().Where(b => b.Code == "A").Select(b => b.Id).SingleAsync()];
        var toa = await fx.Get<ReportService>().TestAsync("select distinct toa from report.hoa_don");
        Assert.Equal(["Toà A"], toa.Rows.Select(r => (string)r[0]!));
    }

    [Theory]
    [InlineData("select password_hash from core.users")]                                            // bảng gốc: không có quyền
    [InlineData("select * from billing.invoices")]
    [InlineData("select query_to_xml('select password_hash from core.users', false, false, '')")]   // chạy SQL lồng vẫn theo quyền tài khoản báo cáo
    [InlineData("select set_config('role', 'postgres', true)")]                                    // không đổi vai trò được
    [InlineData("select * from report.can_ho for update")]                                         // không khoá / ghi
    [InlineData("with x as (delete from pg_temp.report_ctx returning 1) select * from x")]           // không sửa ngữ cảnh dự án
    public async Task Cau_lenh_dong_khong_vuot_quyen(string sql)
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        await fx.As("admin");
        await Assert.ThrowsAsync<ValidationException>(() => fx.Get<ReportService>().TestAsync(sql));
    }

    [Fact]
    public async Task Doi_ngu_canh_du_an_bang_set_config_khong_co_tac_dung()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        await fx.As("admin", "SRR");
        var gpk = await fx.ProjectIdAsync("GPK");
        // tham số phiên tuỳ ý không ảnh hưởng: ngữ cảnh nằm trong bảng tạm, không ghi được
        var r = await fx.Get<ReportService>().TestAsync($"select set_config('app.project_id', '{gpk}', true) as x, (select count(*) from report.can_ho where ma_can like 'C-%') as can_gpk");
        Assert.Equal(0L, r.Rows[0][1]);
    }

    [Fact]
    public async Task Quyen_thiet_ke_va_xuat_bao_cao()
    {
        Assert.SkipUnless(fx.Available, "Không có PostgreSQL");
        await fx.As("ketoan");
        var svc = fx.Get<ReportService>();
        Assert.Contains(await svc.ListAsync(), r => r.Code == "doanh-thu-theo-ky");
        Assert.DoesNotContain(await svc.ListAsync(), r => r.Code == "khach-theo-ngay");          // không có quyền an ninh
        await Assert.ThrowsAsync<ForbiddenException>(() => svc.RunAsync("khach-theo-ngay"));
        await Assert.ThrowsAsync<ForbiddenException>(() => svc.TestAsync("select 1"));             // không có quyền thiết kế
        var csv = svc.ExportCsv(await svc.RunAsync("doanh-thu-theo-ky"));
        Assert.Equal([0xEF, 0xBB, 0xBF], csv[..3]);

        await fx.As("baove");
        await Assert.ThrowsAsync<ForbiddenException>(async () => fx.Get<ReportService>().ExportCsv(await fx.Get<ReportService>().RunAsync("khach-theo-ngay")));

        await fx.As("admin");
        var admin = fx.Get<ReportService>();
        var id = await admin.SaveAsync(new ReportDefinition { Code = "Xe Theo Toa", Name = "Xe theo toà", Sql = "select toa, count(*) as so_xe from report.phuong_tien group by toa", RequiredPermission = Permissions.ResidentView, Chart = ChartKind.Bar, ChartValues = "so_xe" });
        await Assert.ThrowsAsync<ValidationException>(() => admin.SaveAsync(new ReportDefinition { Code = "loi", Name = "Lỗi", Sql = "select * from bang_khong_co" }));
        await fx.As("ketoan");
        var mine = (await fx.Get<ReportService>().ListAsync()).Single(r => r.Code == "xe-theo-toa");
        Assert.False(mine.IsStandard);
        Assert.NotEmpty((await fx.Get<ReportService>().RunAsync("xe-theo-toa")).Rows);
        await fx.As("admin");
        await fx.Get<ReportService>().DeleteAsync(id);
    }
}
