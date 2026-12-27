using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApartmentManager.Modules.Reports;

public enum ChartKind { None = 0, Bar = 1, Line = 2, Pie = 3 }

/// <summary>Báo cáo động do quản trị viên tạo bằng câu lệnh SQL trên các view schema <c>report</c>.</summary>
public class ReportDefinition : Entity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Group { get; set; } = "Báo cáo tự tạo";
    public string Sql { get; set; } = "";
    /// <summary>Quyền cần có để xem báo cáo (null = mọi nhân viên).</summary>
    public string? RequiredPermission { get; set; }
    public ChartKind Chart { get; set; }
    /// <summary>Các cột số vẽ lên biểu đồ (cách nhau dấu phẩy); cột đầu tiên làm nhãn.</summary>
    public string? ChartValues { get; set; }
    public bool IsActive { get; set; } = true;
}

public static class ReportsModel
{
    public static void Configure(ModelBuilder mb)
    {
        mb.Entity<ReportDefinition>(e =>
        {
            e.ToTable("definitions", "reports");
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(60);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Group).HasMaxLength(100);
            e.Property(x => x.RequiredPermission).HasMaxLength(50);
            e.Property(x => x.ChartValues).HasMaxLength(300);
        });
    }
}

public static class ReportsModuleRegistration
{
    public static IServiceCollection AddReportsModule(this IServiceCollection s)
    {
        s.AddSingleton<ReportDatabase>();
        s.AddScoped<ReportEngine>();
        s.AddScoped<ReportService>();
        return s;
    }
}

/// <summary>Chuỗi kết nối của tài khoản báo cáo chỉ đọc (do hạ tầng thiết lập khi khởi động).</summary>
public sealed class ReportDatabase
{
    public string? ConnectionString { get; private set; }
    public string? DisabledReason { get; private set; } = "Chưa thiết lập tài khoản báo cáo.";
    public bool Enabled => ConnectionString is not null;

    public void Configure(string connectionString) { ConnectionString = connectionString; DisabledReason = null; }
    public void Disable(string reason) { ConnectionString = null; DisabledReason = reason; }
}
