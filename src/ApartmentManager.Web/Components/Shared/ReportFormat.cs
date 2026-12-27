using System.Globalization;
using ApartmentManager.Modules.Reports;

namespace ApartmentManager.Web.Components.Shared;

/// <summary>Định dạng giá trị báo cáo theo kiểu cột (tiền, %, ngày...) và theo ngôn ngữ giao diện.</summary>
public static class ReportFormat
{
    private static CultureInfo Cur => CultureInfo.CurrentCulture;

    /// <summary>Giá trị hiển thị: như <see cref="Value"/> và dịch các nhãn chữ (trạng thái, loại...) có trong từ điển.</summary>
    public static string Display(object? v, ColumnKind kind) => v is string s ? T(s) : Value(v, kind);

    public static string Value(object? v, ColumnKind kind) => v switch
    {
        null => "",
        bool b => b ? T("Có") : T("Không"),
        DateOnly d => d.ToString("dd/MM/yyyy"),
        DateTime d when kind == ColumnKind.Date => d.ToString("dd/MM/yyyy"),
        DateTime d => d.ToString("HH:mm dd/MM/yyyy"),
        _ when kind == ColumnKind.Money => $"{Convert.ToDecimal(v).ToString("N0", Cur)} đ",
        _ when kind == ColumnKind.Percent => $"{Convert.ToDecimal(v).ToString("0.#", Cur)}%",
        decimal m => m.ToString(m == decimal.Truncate(m) ? "N0" : "N1", Cur),
        double or float => Convert.ToDouble(v).ToString("N1", Cur),
        int or long or short => Convert.ToInt64(v).ToString("N0", Cur),
        _ => v.ToString() ?? ""
    };

    public static bool IsNumeric(ColumnKind k) => k is ColumnKind.Number or ColumnKind.Money or ColumnKind.Percent;

    public static double? Number(object? v) => v switch
    {
        null => null,
        decimal or double or float or int or long or short => Convert.ToDouble(v),
        _ => null
    };

    /// <summary>Số gọn cho trục biểu đồ: 1,2 tr · 3,4 tỷ (tiếng Anh: 1.2M · 3.4B).</summary>
    public static string Compact(double v, ColumnKind kind)
    {
        var a = Math.Abs(v);
        var s = a >= 1e9 ? T("{0} tỷ", (v / 1e9).ToString("0.#", Cur))
              : a >= 1e6 ? T("{0} tr", (v / 1e6).ToString("0.#", Cur))
              : a >= 1e4 ? $"{(v / 1e3).ToString("0", Cur)} k"
              : v.ToString(a < 10 && a != Math.Floor(a) ? "0.#" : "N0", Cur);
        return kind == ColumnKind.Percent ? s + "%" : s;
    }
}
