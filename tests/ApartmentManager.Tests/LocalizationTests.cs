using System.Globalization;
using System.Text.RegularExpressions;
using ApartmentManager.Web.Localization;

namespace ApartmentManager.Tests;

/// <summary>Song ngữ: mọi chuỗi T("...") trong giao diện có bản tiếng Anh; câu mẫu có số liệu dịch đúng.</summary>
public class LocalizationTests
{
    private static string WebDir()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !Directory.Exists(Path.Combine(d.FullName, "src", "ApartmentManager.Web"))) d = d.Parent;
        return Path.Combine(d!.FullName, "src", "ApartmentManager.Web");
    }

    private static void InEnglish(Action a) => InCulture("en-US", a);

    private static void InCulture(string name, Action a)
    {
        var (c, u) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try { CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo(name); a(); }
        finally { CultureInfo.CurrentCulture = c; CultureInfo.CurrentUICulture = u; }
    }

    [Fact]
    public void Moi_chuoi_T_trong_giao_dien_deu_co_ban_dich()
    {
        var call = new Regex(@"\bT\(\s*""((?:[^""\\]|\\.)*)""");
        var missing = new List<string>();
        foreach (var f in Directory.EnumerateFiles(WebDir(), "*.*", SearchOption.AllDirectories)
                     .Where(f => (f.EndsWith(".razor") || f.EndsWith(".cs")) && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")))
        {
            foreach (Match m in call.Matches(File.ReadAllText(f)))
            {
                var key = Regex.Unescape(m.Groups[1].Value);
                if (Regex.IsMatch(key, @"[àáạảãâầấậẩẫăằắặẳẵèéẹẻẽêềếệểễìíịỉĩòóọỏõôồốộổỗơờớợởỡùúụủũưừứựửữỳýỵỷỹđĐ]") && !L10n.EnglishTable.ContainsKey(key))
                    missing.Add($"{Path.GetFileName(f)}: {key}");
            }
        }
        Assert.True(missing.Count == 0, "Thiếu bản dịch trong Localization/en.json:\n" + string.Join("\n", missing.Distinct()));
    }

    [Fact]
    public void Dich_chuoi_va_cau_mau()
    {
        InCulture("vi-VN", () => Assert.Equal("Hoá đơn", L10n.T("Hoá đơn")));   // tiếng Việt: giữ nguyên
        InEnglish(() =>
        {
            Assert.Equal("Invoices", L10n.T("Hoá đơn"));
            Assert.Equal("1–20 of 62 records", L10n.T("{0}–{1} / {2} bản ghi", 1, 20, 62));
            // thông báo lỗi đã ghép số liệu từ phân hệ → khớp câu mẫu
            Assert.Equal("Building A has only 6 floors.", L10n.T("Toà A chỉ có 6 tầng."));
            Assert.Equal("Not found: building.", L10n.T("Không tìm thấy toà nhà."));
            // dữ liệu người dùng không có trong từ điển: giữ nguyên
            Assert.Equal("Nguyễn Văn An", L10n.T("Nguyễn Văn An"));
        });
    }
}
