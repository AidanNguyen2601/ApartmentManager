using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace ApartmentManager.Modules.Reports;

public sealed record SchemaColumn(string View, string Column, string Type);

public sealed class ReportService(IAppDbFactory dbf, ICurrentUser me, ReportEngine engine)
{
    private bool CanRun(string? permission) => permission is null || me.HasPermission(permission);

    /// <summary>Báo cáo người dùng được xem: báo cáo chuẩn + báo cáo tự tạo đang dùng.</summary>
    public async Task<List<ReportInfo>> ListAsync(CancellationToken ct = default)
    {
        me.RequireProject();
        var custom = await CustomInfosAsync(activeOnly: true, ct);
        return StandardReports.All.Concat(custom).Where(r => CanRun(r.RequiredPermission)).ToList();
    }

    public async Task<ReportInfo> GetAsync(string code, CancellationToken ct = default)
    {
        var r = StandardReports.All.FirstOrDefault(x => x.Code == code)
                ?? (await CustomInfosAsync(activeOnly: !me.HasPermission(Permissions.ReportDesign), ct)).FirstOrDefault(x => x.Code == code)
                ?? throw new NotFoundException("báo cáo");
        if (!CanRun(r.RequiredPermission)) throw new ForbiddenException();
        return r;
    }

    public async Task<ReportResult> RunAsync(string code, IReadOnlyDictionary<string, object>? values = null, CancellationToken ct = default)
    {
        var r = await GetAsync(code, ct);
        return await engine.RunAsync(r.Sql, values, ct);
    }

    private async Task<List<ReportInfo>> CustomInfosAsync(bool activeOnly, CancellationToken ct)
    {
        await using var db = dbf.Create();
        var list = await db.Set<ReportDefinition>().AsNoTracking().Where(x => !activeOnly || x.IsActive).OrderBy(x => x.Group).ThenBy(x => x.Name).ToListAsync(ct);
        return list.Select(ToInfo).ToList();
    }

    private static ReportInfo ToInfo(ReportDefinition d) => new(d.Code, d.Name, d.Description ?? "", d.Group, d.Sql, d.RequiredPermission, d.Chart,
        (d.ChartValues ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), false, d.Id);

    // ---------------- Báo cáo động (chỉ người có quyền thiết kế) ----------------

    public async Task<List<ReportDefinition>> CustomListAsync(CancellationToken ct = default)
    {
        me.Require(Permissions.ReportDesign);
        await using var db = dbf.Create();
        return await db.Set<ReportDefinition>().AsNoTracking().OrderBy(x => x.Group).ThenBy(x => x.Name).ToListAsync(ct);
    }

    public async Task<ReportDefinition> CustomGetAsync(Guid id, CancellationToken ct = default)
    {
        me.Require(Permissions.ReportDesign);
        await using var db = dbf.Create();
        return await db.Set<ReportDefinition>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("báo cáo");
    }

    /// <summary>Chạy thử câu lệnh đang soạn (không lưu).</summary>
    public Task<ReportResult> TestAsync(string sql, IReadOnlyDictionary<string, object>? values = null, CancellationToken ct = default)
    {
        me.Require(Permissions.ReportDesign);
        return engine.RunAsync(sql, values, ct);
    }

    public async Task<Guid> SaveAsync(ReportDefinition m, CancellationToken ct = default)
    {
        me.Require(Permissions.ReportDesign);
        var code = Regex.Replace((m.Code ?? "").Trim().ToLowerInvariant(), @"[^a-z0-9-]+", "-").Trim('-');
        new Guard().NotEmpty(m.Name, "Name", "Tên báo cáo").Require(code.Length >= 3, "Code", "Mã báo cáo ít nhất 3 ký tự (chữ không dấu, số, gạch).")
            .Require(m.RequiredPermission is null || Permissions.Find(m.RequiredPermission) is not null, "RequiredPermission", "Quyền không hợp lệ.").ThrowIfInvalid();
        var sql = ReportEngine.Validate(m.Sql);
        if (StandardReports.All.Any(r => r.Code == code)) throw new ValidationException("Mã trùng với một báo cáo chuẩn.");
        await engine.RunAsync(sql, null, ct); // câu lệnh phải chạy được trước khi lưu

        await using var db = dbf.Create();
        if (await db.Set<ReportDefinition>().AnyAsync(x => x.Code == code && x.Id != m.Id, ct)) throw new ValidationException("Mã báo cáo đã tồn tại.");
        var e = await db.Set<ReportDefinition>().FirstOrDefaultAsync(x => x.Id == m.Id, ct);
        if (e is null) { e = new ReportDefinition(); db.Set<ReportDefinition>().Add(e); }
        e.Code = code; e.Name = m.Name.Trim(); e.Description = TextUtil.Trim(m.Description); e.Group = TextUtil.Trim(m.Group) ?? "Báo cáo tự tạo";
        e.Sql = sql; e.RequiredPermission = m.RequiredPermission; e.Chart = m.Chart; e.ChartValues = TextUtil.Trim(m.ChartValues); e.IsActive = m.IsActive;
        await db.SaveChangesAsync(ct);
        return e.Id;
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        me.Require(Permissions.ReportDesign);
        await using var db = dbf.Create();
        await db.Set<ReportDefinition>().Where(x => x.Id == id).ExecuteDeleteAsync(ct);
    }

    /// <summary>Danh sách view và cột trong schema report (cho màn hình thiết kế).</summary>
    public async Task<List<SchemaColumn>> SchemaAsync(CancellationToken ct = default)
    {
        me.Require(Permissions.ReportDesign);
        var r = await engine.RunAsync("""
            SELECT table_name::text, column_name::text, data_type::text FROM information_schema.columns
            WHERE table_schema = 'report' AND column_name NOT IN ('id', 'building_id') ORDER BY table_name, ordinal_position
            """, null, ct);
        return r.Rows.Select(x => new SchemaColumn((string)x[0]!, (string)x[1]!, (string)x[2]!)).ToList();
    }

    // ---------------- Xuất file ----------------

    /// <summary>Xuất CSV (UTF-8 có BOM, mở thẳng bằng Excel tiếng Việt).</summary>
    public byte[] ExportCsv(ReportResult r)
    {
        me.Require(Permissions.ReportExport);
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", r.Columns.Select(c => Csv(c.Name))));
        foreach (var row in r.Rows)
            sb.AppendLine(string.Join(",", row.Select((v, i) => Csv(Text(v, r.Columns[i].Kind)))));
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    private static string Text(object? v, ColumnKind kind) => v switch
    {
        null => "",
        bool b => b ? "Có" : "Không",
        DateOnly d => d.ToString("dd/MM/yyyy"),
        DateTime d when kind == ColumnKind.Date => d.ToString("dd/MM/yyyy"),
        DateTime d => d.ToString("dd/MM/yyyy HH:mm"),
        decimal m => m.ToString(CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => v.ToString() ?? ""
    };

    private static string Csv(string s) => s.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
}
