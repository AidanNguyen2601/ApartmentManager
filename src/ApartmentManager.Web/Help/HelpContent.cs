using System.Collections.Concurrent;
using System.Reflection;
using System.Text.RegularExpressions;
using Markdig;

namespace ApartmentManager.Web.Help;

/// <summary>Một mục trong mục lục trợ giúp.</summary>
public sealed record HelpTocItem(string Id, string Title, int Level, string Part);

/// <summary>Một phần trợ giúp đã dựng sẵn HTML.</summary>
public sealed record HelpPart(string Key, string Title, string Html, IReadOnlyList<HelpTocItem> Toc);

/// <summary>
/// Nội dung trợ giúp: file Markdown nhúng trong <c>Help/{vi|en}/*.md</c>; tiêu đề dạng <c>## Tên {#ma-muc}</c>.
/// Mã mục màn hình suy ra từ đường dẫn (xem <see cref="KeyForPath"/>), nên nút "?" trên mỗi trang tự trỏ đúng mục.
/// </summary>
public static partial class HelpContent
{
    public static readonly string[] Parts = ["start", "scenarios", "screens", "resident-app"];
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();
    private static readonly ConcurrentDictionary<string, IReadOnlyList<HelpPart>> Cache = new();

    public static IReadOnlyList<HelpPart> Load(string lang) => Cache.GetOrAdd(lang, l => Parts.Select(p => Build(l, p)).Where(p => p is not null).Cast<HelpPart>().ToList());

    /// <summary>Có mục trợ giúp với mã này không (để hiện nút "?").</summary>
    public static bool Has(string lang, string id) => Load(lang).Any(p => p.Toc.Any(t => t.Id == id));

    /// <summary>Đường dẫn trang → mã mục: /billing/invoices → billing-invoices; /tickets/{guid} → tickets-detail; / → home.</summary>
    public static string KeyForPath(string relativePath)
    {
        var path = relativePath.Split('?', '#')[0].Trim('/');
        if (path.Length == 0) return "home";
        var segs = path.Split('/', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (segs[0] == "reports" && segs.Count > 1 && segs[1] != "designer") return "reports-view";
        var parts = new List<string>();
        foreach (var s in segs)
        {
            if (Guid.TryParse(s, out _) || s.All(char.IsDigit)) { parts.Add("detail"); break; }
            parts.Add(s.ToLowerInvariant());
        }
        return string.Join("-", parts);
    }

    private static HelpPart? Build(string lang, string part)
    {
        var md = Read(lang, part) ?? (lang != "vi" ? Read("vi", part) : null);
        if (md is null) return null;
        var title = TitleLine().Match(md) is { Success: true } m ? m.Groups[1].Value.Trim() : part;
        var toc = Heading().Matches(md).Select(h => new HelpTocItem(h.Groups[3].Value, h.Groups[2].Value.Trim(), h.Groups[1].Value.Length, part)).ToList();
        return new HelpPart(part, title, Markdown.ToHtml(md, Pipeline), toc);
    }

    private static string? Read(string lang, string part)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream($"ApartmentManager.Web.Help.{lang}.{part}.md");
        if (s is null) return null;
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }

    [GeneratedRegex(@"^#\s+(.+)$", RegexOptions.Multiline)]
    private static partial Regex TitleLine();
    [GeneratedRegex(@"^(#{2,3})\s+(.+?)\s*\{#([a-z0-9-]+)\}\s*$", RegexOptions.Multiline)]
    private static partial Regex Heading();
}
