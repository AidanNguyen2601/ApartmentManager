using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ApartmentManager.Web.Localization;

/// <summary>
/// Song ngữ Việt – Anh. Chuỗi gốc là tiếng Việt (viết thẳng trong giao diện); bản tiếng Anh nằm trong
/// <c>Localization/en.json</c> (khoá = câu tiếng Việt). Thiếu bản dịch thì hiện tiếng Việt.
/// Khoá có {0}, {1}... vừa dùng với <see cref="T(string, object?[])"/> vừa khớp được câu đã ghép sẵn số liệu
/// (thông báo lỗi từ các phân hệ).
/// </summary>
public static partial class L10n
{
    public const string Vietnamese = "vi-VN";
    public const string English = "en-US";
    public static readonly string[] Supported = [Vietnamese, English];

    private static readonly Lazy<Dictionary<string, string>> En = new(Load);
    private static readonly Lazy<List<(Regex Pattern, string Template)>> EnPatterns = new(BuildPatterns);

    public static bool IsEnglish => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en";
    public static string Lang => IsEnglish ? "en" : "vi";

    /// <summary>Dịch một chuỗi giao diện theo ngôn ngữ hiện tại.</summary>
    public static string T(string? vi)
    {
        if (string.IsNullOrEmpty(vi) || !IsEnglish) return vi ?? "";
        if (En.Value.TryGetValue(vi, out var en)) return en;
        var trimmed = vi.Trim();
        if (trimmed.Length != vi.Length && En.Value.TryGetValue(trimmed, out en)) return vi.Replace(trimmed, en);
        foreach (var (pattern, template) in EnPatterns.Value)
        {
            var m = pattern.Match(vi);
            // giá trị điền vào chỗ trống cũng dịch nếu là từ có trong từ điển (vd "toà nhà" trong "Không tìm thấy toà nhà.")
            if (m.Success) return string.Format(CultureInfo.CurrentCulture, template,
                m.Groups.Cast<Group>().Skip(1).Select(g => (object)(En.Value.TryGetValue(g.Value, out var w) ? w : g.Value)).ToArray());
        }
        return vi;
    }

    /// <summary>Dịch theo ngữ cảnh: ưu tiên khoá "ngữ_cảnh|câu" (vd tiêu đề cột "col|Căn hộ" = "Apartment" khác menu "Apartments").</summary>
    public static string TFor(string context, string? vi)
    {
        if (string.IsNullOrEmpty(vi) || !IsEnglish) return vi ?? "";
        return En.Value.TryGetValue(context + "|" + vi, out var en) ? en : T(vi);
    }

    /// <summary>Dịch câu mẫu rồi điền tham số: T("{0} bản ghi", n).</summary>
    public static string T(string vi, params object?[] args) => string.Format(CultureInfo.CurrentCulture, T(vi), args);

    /// <summary>Số khoá đã có bản dịch (cho kiểm thử).</summary>
    public static IReadOnlyDictionary<string, string> EnglishTable => En.Value;

    private static Dictionary<string, string> Load()
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ApartmentManager.Web.Localization.en.json");
        if (s is null) return [];
        return JsonSerializer.Deserialize<Dictionary<string, string>>(s) ?? [];
    }

    private static List<(Regex, string)> BuildPatterns() => En.Value
        .Where(kv => Placeholder().IsMatch(kv.Key))
        .OrderByDescending(kv => kv.Key.Length) // câu dài (cụ thể hơn) thử trước
        .Select(kv => (new Regex("^" + Placeholder().Replace(Regex.Escape(kv.Key).Replace(@"\{", "{"), "(.+?)") + "$", RegexOptions.Singleline | RegexOptions.CultureInvariant), kv.Value))
        .ToList();

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex Placeholder();
}
