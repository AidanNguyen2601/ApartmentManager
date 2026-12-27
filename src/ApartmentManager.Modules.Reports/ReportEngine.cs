using System.Data;
using System.Diagnostics;
using System.Text.RegularExpressions;
using ApartmentManager.SharedKernel;
using Npgsql;
using NpgsqlTypes;

namespace ApartmentManager.Modules.Reports;

public enum ParamKind { Date, Period }

/// <summary>Tham số dùng được trong câu lệnh: @tu_ngay, @den_ngay (ngày), @tu_ky, @den_ky (kỳ yyyyMM).</summary>
public sealed record ReportParam(string Name, string Label, ParamKind Kind);

public enum ColumnKind { Text, Number, Money, Percent, Date, DateTime, Bool }

public sealed record ReportColumn(string Name, ColumnKind Kind);

public sealed record ReportResult(IReadOnlyList<ReportColumn> Columns, IReadOnlyList<object?[]> Rows, bool Truncated, long ElapsedMs);

/// <summary>
/// Chạy câu lệnh báo cáo an toàn:
/// kết nối riêng bằng tài khoản chỉ được đọc schema <c>report</c>; giao dịch chỉ đọc; giới hạn thời gian và số dòng;
/// một câu SELECT duy nhất; dự án / toà của người dùng đặt trong bảng tạm của phiên (view tự lọc theo đó).
/// </summary>
public sealed partial class ReportEngine(ReportDatabase rdb, ICurrentUser me, IClock clock)
{
    public const int MaxRows = 5000;
    public const int TimeoutSeconds = 15;

    public static readonly IReadOnlyList<ReportParam> KnownParams =
    [
        new("tu_ngay", "Từ ngày", ParamKind.Date),
        new("den_ngay", "Đến ngày", ParamKind.Date),
        new("tu_ky", "Từ kỳ", ParamKind.Period),
        new("den_ky", "Đến kỳ", ParamKind.Period),
    ];

    /// <summary>Tham số xuất hiện trong câu lệnh (theo thứ tự khai báo).</summary>
    public static List<ReportParam> ParamsOf(string sql)
    {
        var used = ParamRegex().Matches(StripLiterals(sql)).Select(m => m.Groups[1].Value.ToLowerInvariant()).ToHashSet();
        return KnownParams.Where(p => used.Contains(p.Name)).ToList();
    }

    /// <summary>Giá trị mặc định: 3 tháng gần nhất / 6 kỳ đã qua và kỳ hiện tại.</summary>
    public Dictionary<string, object> DefaultValues()
    {
        var today = clock.Today;
        var cur = Period.Of(today);
        var from = cur;
        for (var i = 0; i < 6; i++) from = Period.Previous(from); // 6 kỳ trước + kỳ hiện tại (kỳ hiện tại thường chưa phát hành)
        return new()
        {
            ["tu_ngay"] = new DateOnly(today.Year, today.Month, 1).AddMonths(-2),
            ["den_ngay"] = today,
            ["tu_ky"] = from,
            ["den_ky"] = cur,
        };
    }

    /// <summary>Kiểm tra câu lệnh của người dùng: một câu SELECT / WITH, không có dấu chấm phẩy giữa câu.</summary>
    public static string Validate(string? sql)
    {
        var s = (sql ?? "").Trim();
        while (s.EndsWith(';')) s = s[..^1].TrimEnd();
        if (s.Length == 0) throw new ValidationException("Nhập câu lệnh SELECT.");
        if (s.Length > 20_000) throw new ValidationException("Câu lệnh quá dài.");
        var bare = StripLiterals(s);
        if (bare.Contains(';')) throw new ValidationException("Chỉ được một câu lệnh (không dùng dấu ;).");
        var first = FirstWord().Match(bare).Groups[1].Value.ToUpperInvariant();
        if (first is not ("SELECT" or "WITH")) throw new ValidationException("Câu lệnh phải bắt đầu bằng SELECT hoặc WITH.");
        return s;
    }

    public async Task<ReportResult> RunAsync(string sql, IReadOnlyDictionary<string, object>? values = null, CancellationToken ct = default)
    {
        if (!rdb.Enabled) throw new AppException("Chức năng báo cáo chưa sẵn sàng: " + rdb.DisabledReason);
        var pid = me.RequireProject();
        var body = Validate(sql);
        var defaults = DefaultValues();

        var sw = Stopwatch.StartNew();
        await using var conn = new NpgsqlConnection(rdb.ConnectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        try
        {
            await using (var setup = new NpgsqlCommand(
                "CREATE TEMP TABLE report_ctx (project_id uuid, buildings uuid[]) ON COMMIT DROP; " +
                "INSERT INTO report_ctx VALUES (@p, @b); " +
                $"SET LOCAL statement_timeout = '{TimeoutSeconds}s'; SET LOCAL TIME ZONE 'Asia/Ho_Chi_Minh'; SET TRANSACTION READ ONLY;", conn, tx))
            {
                setup.Parameters.AddWithValue("p", pid);
                setup.Parameters.Add(new NpgsqlParameter("b", NpgsqlDbType.Array | NpgsqlDbType.Uuid) { Value = (object?)me.BuildingScope?.ToArray() ?? DBNull.Value });
                await setup.ExecuteNonQueryAsync(ct);
            }

            await using var cmd = new NpgsqlCommand($"SELECT * FROM (\n{body}\n) AS bao_cao LIMIT {MaxRows + 1}", conn, tx) { CommandTimeout = TimeoutSeconds + 5 };
            foreach (var p in ParamsOf(body))
            {
                var v = values is not null && values.TryGetValue(p.Name, out var given) ? given : defaults[p.Name];
                cmd.Parameters.Add(p.Kind == ParamKind.Date
                    ? new NpgsqlParameter(p.Name, NpgsqlDbType.Date) { Value = v is DateOnly d ? d : DateOnly.FromDateTime(Convert.ToDateTime(v)) }
                    : new NpgsqlParameter(p.Name, NpgsqlDbType.Integer) { Value = Convert.ToInt32(v) });
            }

            await using var reader = await cmd.ExecuteReaderAsync(ct);
            var cols = Enumerable.Range(0, reader.FieldCount).Select(i => new ReportColumn(reader.GetName(i), KindOf(reader.GetName(i), reader.GetDataTypeName(i)))).ToList();
            var rows = new List<object?[]>();
            while (await reader.ReadAsync(ct))
            {
                var row = new object?[reader.FieldCount];
                for (var i = 0; i < row.Length; i++) row[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                rows.Add(row);
            }
            var truncated = rows.Count > MaxRows;
            if (truncated) rows.RemoveAt(rows.Count - 1);
            return new ReportResult(cols, rows, truncated, sw.ElapsedMilliseconds);
        }
        catch (PostgresException ex)
        {
            throw new ValidationException(ex.SqlState switch
            {
                "57014" => $"Câu lệnh chạy quá {TimeoutSeconds} giây, đã dừng. Hãy thu hẹp điều kiện lọc.",
                "42501" => "Câu lệnh truy cập dữ liệu không được phép. Chỉ dùng các view trong schema report (xem danh sách bên cạnh).",
                "25006" => "Báo cáo chỉ được đọc dữ liệu, không được thay đổi.",
                _ => $"Lỗi câu lệnh: {ex.MessageText}" + (ex.Position > 0 ? $" (vị trí {ex.Position})" : "")
            });
        }
        finally
        {
            await tx.RollbackAsync(CancellationToken.None);
        }
    }

    private static ColumnKind KindOf(string name, string dbType)
    {
        var n = name.ToLowerInvariant();
        var t = dbType.ToLowerInvariant();
        if (t == "boolean") return ColumnKind.Bool;
        if (t == "date") return ColumnKind.Date;
        if (t.StartsWith("timestamp")) return ColumnKind.DateTime;
        if (t is "numeric" or "integer" or "bigint" or "smallint" or "double precision" or "real")
        {
            if (n.Contains('%') || n.Contains("tỷ lệ") || n.StartsWith("ty_le")) return ColumnKind.Percent;
            string[] money = ["tiền", "tien", "phí", "phi", "thu", "nợ", "giá", "gia", "chi phí", "chi_phi", "doanh", "còn lại", "con_lai"];
            if (t != "integer" && t != "bigint" && money.Any(n.Contains)) return ColumnKind.Money;
            return ColumnKind.Number;
        }
        return ColumnKind.Text;
    }

    /// <summary>Bỏ nội dung chuỗi '...', tên trong "..." và chú thích để kiểm tra cấu trúc câu lệnh.</summary>
    private static string StripLiterals(string sql) => LiteralRegex().Replace(sql, " ");

    [GeneratedRegex(@"'(?:[^']|'')*'|""(?:[^""]|"""")*""|--[^\n]*|/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex LiteralRegex();
    [GeneratedRegex(@"(?<![\w@])@([A-Za-z_]\w*)")]
    private static partial Regex ParamRegex();
    [GeneratedRegex(@"^[\s(]*(\w+)")]
    private static partial Regex FirstWord();
}
