using ApartmentManager.Modules.Reports;
using ApartmentManager.SharedKernel;
using MudBlazor;

namespace ApartmentManager.Web.Components.Pages.Dashboard;

public enum WidgetSize { Third = 4, Half = 6, TwoThirds = 8, Full = 12 }

/// <summary>Một widget trên trang Tổng quan của người dùng (lưu trong cấu hình riêng, khoá "dashboard").</summary>
public sealed class WidgetConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    /// <summary>kpi | todo | periods | shortcuts | report:&lt;mã báo cáo&gt;</summary>
    public string Type { get; set; } = "";
    public WidgetSize Size { get; set; } = WidgetSize.Half;
}

public sealed class DashboardLayout
{
    public List<WidgetConfig> Widgets { get; set; } = [];
}

public sealed record WidgetDef(string Type, string Title, string Description, string Icon, WidgetSize DefaultSize, string Group);

public static class WidgetCatalog
{
    public const string PrefKey = "dashboard";

    private static readonly WidgetDef[] BuiltIn =
    [
        new("kpi", "Chỉ số tổng quan", "Số căn, tỷ lệ lấp đầy, tỷ lệ thu phí kỳ gần nhất, phản ánh đang mở, đánh giá cư dân", Icons.Material.Outlined.Speed, WidgetSize.Full, "Chung"),
        new("todo", "Việc cần xử lý", "Đếm việc chờ xử lý của các phân hệ bạn phụ trách", Icons.Material.Outlined.Checklist, WidgetSize.TwoThirds, "Chung"),
        new("periods", "Thu phí các kỳ gần đây", "Tiến độ thu phí 4 kỳ gần nhất", Icons.Material.Outlined.Payments, WidgetSize.Third, "Phí & hoá đơn"),
        new("shortcuts", "Lối tắt", "Các chức năng bạn dùng được", Icons.Material.Outlined.Apps, WidgetSize.Third, "Chung"),
    ];

    /// <summary>Widget người dùng thêm được: widget sẵn có + mọi báo cáo được xem.</summary>
    public static List<WidgetDef> Available(ICurrentUser me, IEnumerable<ReportInfo> reports)
    {
        var list = BuiltIn.Where(w => w.Type != "periods" || me.HasPermission(Permissions.BillingView)).ToList();
        list.AddRange(reports.Select(r => new WidgetDef("report:" + r.Code, r.Name, r.Description,
            r.Chart == ChartKind.None ? Icons.Material.Outlined.TableChart : r.Chart == ChartKind.Line ? Icons.Material.Outlined.ShowChart : Icons.Material.Outlined.BarChart,
            r.Chart == ChartKind.None ? WidgetSize.Half : WidgetSize.Half, "Báo cáo · " + r.Group)));
        return list;
    }

    /// <summary>Bố cục mặc định theo quyền của người dùng.</summary>
    public static DashboardLayout Default(ICurrentUser me, IReadOnlyCollection<string> reportCodes)
    {
        var w = new List<WidgetConfig> { new() { Type = "kpi", Size = WidgetSize.Full }, new() { Type = "todo", Size = WidgetSize.TwoThirds } };
        if (me.HasPermission(Permissions.BillingView)) w.Add(new() { Type = "periods", Size = WidgetSize.Third });
        else w.Add(new() { Type = "shortcuts", Size = WidgetSize.Third });
        foreach (var code in new[] { "doanh-thu-theo-ky", "phan-anh-theo-loai", "khach-theo-ngay", "tong-hop-tuoi-no", "bao-tri-den-han" })
            if (reportCodes.Contains(code) && w.Count < 7) w.Add(new() { Type = "report:" + code, Size = WidgetSize.Half });
        return new DashboardLayout { Widgets = w };
    }
}
