using System.Text.RegularExpressions;
using ApartmentManager.Web.Help;

namespace ApartmentManager.Tests;

/// <summary>Trợ giúp: mỗi màn hình có mục hướng dẫn ở cả tiếng Việt và tiếng Anh; mã mục suy đúng từ đường dẫn.</summary>
public class HelpTests
{
    [Theory]
    [InlineData("/", "home")]
    [InlineData("/billing/invoices", "billing-invoices")]
    [InlineData("/billing/invoices/0193f1a2-1111-7c3e-9a00-000000000001", "billing-invoices-detail")]
    [InlineData("/reports/doanh-thu-theo-ky", "reports-view")]
    [InlineData("/reports/designer?id=1", "reports-designer")]
    [InlineData("/tickets?status=New", "tickets")]
    public void Ma_muc_theo_duong_dan(string path, string key) => Assert.Equal(key, HelpContent.KeyForPath(path));

    [Fact]
    public void Moi_man_hinh_deu_co_huong_dan_hai_ngon_ngu()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !Directory.Exists(Path.Combine(d.FullName, "src", "ApartmentManager.Web"))) d = d.Parent;
        var pages = Path.Combine(d!.FullName, "src", "ApartmentManager.Web", "Components", "Pages");
        var routes = Directory.EnumerateFiles(pages, "*.razor", SearchOption.AllDirectories)
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"^@page ""([^""]+)""", RegexOptions.Multiline).Select(m => m.Groups[1].Value))
            .Where(r => r is not "/login" and not "/help")
            .Select(r => Regex.Replace(r, @"\{[^}]+\}", Guid.Empty.ToString()))     // tham số đường dẫn → như trang chi tiết
            .Select(r => r.StartsWith("/reports/0") ? "/reports/x" : r)
            .Distinct().ToList();
        Assert.NotEmpty(routes);
        var missing = routes.SelectMany(r => new[] { "vi", "en" }.Where(l => !HelpContent.Has(l, HelpContent.KeyForPath(r))).Select(l => $"{l}: {r} → #{HelpContent.KeyForPath(r)}")).ToList();
        Assert.True(missing.Count == 0, "Thiếu mục hướng dẫn:\n" + string.Join("\n", missing));
        Assert.Equal(HelpContent.Load("vi").SelectMany(p => p.Toc).Select(t => t.Id).Order(), HelpContent.Load("en").SelectMany(p => p.Toc).Select(t => t.Id).Order());
        // Mọi phần trợ giúp (kể cả hướng dẫn app cư dân) đều nạp được ở cả hai ngôn ngữ
        foreach (var lang in new[] { "vi", "en" })
            Assert.Equal(HelpContent.Parts, HelpContent.Load(lang).Select(p => p.Key));
        // bản tiếng Anh có file riêng (không rơi về tiếng Việt)
        Assert.Equal("Resident app", HelpContent.Load("en").Single(p => p.Key == "resident-app").Title);
    }
}
