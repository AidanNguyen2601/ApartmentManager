using ApartmentManager.Modules.Core.Application;
using ApartmentManager.SharedKernel;
using MudBlazor;

namespace ApartmentManager.Web.Components.Layout;

public enum MenuPosition { Left, Right, Top, Bottom }
public enum ThemeMode { Light, Dark, System }
public enum FontScale { Small, Normal, Large }

/// <summary>Cấu hình giao diện của một người dùng (lưu trong core.user_preferences, khoá "ui").</summary>
public sealed class UiSettings
{
    public MenuPosition Menu { get; set; } = MenuPosition.Left;
    /// <summary>Menu dọc thu nhỏ chỉ còn biểu tượng.</summary>
    public bool MenuMini { get; set; }
    public ThemeMode Mode { get; set; } = ThemeMode.Light;
    public string Primary { get; set; } = UiOptions.DefaultPrimary;
    public string Font { get; set; } = UiOptions.DefaultFont;
    public FontScale Size { get; set; } = FontScale.Normal;
    /// <summary>Ngôn ngữ giao diện: vi | en.</summary>
    public string? Language { get; set; } // null = chưa chọn (theo cookie trình duyệt)
    /// <summary>Nhóm menu đang thu gọn.</summary>
    public HashSet<string> CollapsedGroups { get; set; } = [];

    public UiSettings Clone() => new()
    {
        Menu = Menu, MenuMini = MenuMini, Mode = Mode, Primary = Primary, Font = Font, Size = Size, Language = Language,
        CollapsedGroups = [.. CollapsedGroups]
    };
}

public static class UiOptions
{
    public const string DefaultPrimary = "#1565C0";
    public const string DefaultFont = "segoe";

    public static readonly IReadOnlyList<(string Hex, string Name)> Colors =
    [
        ("#1565C0", "Xanh dương"), ("#00897B", "Xanh ngọc"), ("#2E7D32", "Xanh lá"), ("#6A1B9A", "Tím"),
        ("#C62828", "Đỏ"), ("#E65100", "Cam"), ("#455A64", "Xám xanh"), ("#AD1457", "Hồng"),
    ];

    /// <summary>Chỉ dùng font có sẵn trên máy (chạy được cả khi không có Internet), đều hiển thị tốt tiếng Việt.</summary>
    public static readonly IReadOnlyList<(string Key, string Name, string[] Stack)> Fonts =
    [
        ("segoe", "Segoe UI (mặc định)", ["Segoe UI", "Roboto", "Helvetica Neue", "Arial", "sans-serif"]),
        ("arial", "Arial", ["Arial", "Helvetica", "sans-serif"]),
        ("tahoma", "Tahoma", ["Tahoma", "Verdana", "sans-serif"]),
        ("roboto", "Roboto", ["Roboto", "Segoe UI", "Arial", "sans-serif"]),
        ("serif", "Times New Roman (có chân)", ["Times New Roman", "Georgia", "serif"]),
    ];

    public static string[] FontStack(string key) => Fonts.FirstOrDefault(f => f.Key == key).Stack ?? Fonts[0].Stack;

    public static string RootFontSize(FontScale s) => s switch { FontScale.Small => "14px", FontScale.Large => "18px", _ => "16px" };

    public static string PositionName(MenuPosition p) => p switch
    {
        MenuPosition.Left => "Trái", MenuPosition.Right => "Phải", MenuPosition.Top => "Trên", _ => "Dưới"
    };

    /// <summary>Làm tối màu (cho thanh trên cùng theo màu chủ đạo).</summary>
    public static string Darken(string hex, double factor)
    {
        if (!IsHex(hex)) hex = DefaultPrimary;
        int C(int i) => (int)Math.Round(Convert.ToInt32(hex.Substring(i, 2), 16) * factor);
        return $"#{C(1):X2}{C(3):X2}{C(5):X2}";
    }

    public static bool IsHex(string? s) =>
        s is { Length: 7 } && s[0] == '#' && s.Skip(1).All(Uri.IsHexDigit);
}

/// <summary>Cấu hình giao diện của phiên hiện tại: nạp khi vào trang, đổi là áp dụng ngay và lưu lại.</summary>
public sealed class UserUi(PreferenceService prefs, ILogger<UserUi> log)
{
    public const string Key = "ui";
    public UiSettings Settings { get; private set; } = new();
    public bool Loaded { get; private set; }
    /// <summary>Hệ điều hành đang để chế độ tối (dùng khi Mode = System).</summary>
    public bool SystemDark { get; set; }
    public bool IsDark => Settings.Mode == ThemeMode.Dark || (Settings.Mode == ThemeMode.System && SystemDark);
    public event Action? Changed;

    public async Task LoadAsync()
    {
        if (Loaded) return;
        try { Settings = await prefs.GetAsync<UiSettings>(Key) ?? new(); }
        catch (Exception ex) { log.LogWarning(ex, "Không đọc được cấu hình giao diện"); }
        if (!UiOptions.IsHex(Settings.Primary)) Settings.Primary = UiOptions.DefaultPrimary;
        Loaded = true;
        Theme = BuildTheme(Settings);
    }

    public MudTheme Theme { get; private set; } = BuildTheme(new());

    /// <summary>Áp dụng thay đổi ngay và lưu (lỗi lưu không chặn giao diện).</summary>
    public async Task UpdateAsync(Action<UiSettings> change)
    {
        change(Settings);
        if (!UiOptions.IsHex(Settings.Primary)) Settings.Primary = UiOptions.DefaultPrimary;
        Theme = BuildTheme(Settings);
        Changed?.Invoke();
        try { await prefs.SaveAsync(Key, Settings); }
        catch (Exception ex) { log.LogWarning(ex, "Không lưu được cấu hình giao diện"); }
    }

    public Task ResetAsync() => UpdateAsync(s =>
    {
        var d = new UiSettings();
        s.Menu = d.Menu; s.MenuMini = d.MenuMini; s.Mode = d.Mode; s.Primary = d.Primary; s.Font = d.Font; s.Size = d.Size;
        s.CollapsedGroups.Clear();
    });

    public void NotifySystemDark(bool dark)
    {
        if (SystemDark == dark) return;
        SystemDark = dark;
        Changed?.Invoke();
    }

    private static MudTheme BuildTheme(UiSettings s) => new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = s.Primary, Secondary = "#00897B", Tertiary = "#E65100",
            AppbarBackground = UiOptions.Darken(s.Primary, 0.62), AppbarText = "#FFFFFF",
            Background = "#F4F6F9", Surface = "#FFFFFF", DrawerBackground = "#FFFFFF",
            TextPrimary = "#1F2937", TextSecondary = "#5B6472", Divider = "#E3E7ED", LinesDefault = "#E3E7ED"
        },
        PaletteDark = new PaletteDark
        {
            Primary = s.Primary, Secondary = "#26A69A", Tertiary = "#FB8C00",
            AppbarBackground = "#151A21", AppbarText = "#E6EAF0",
            Background = "#0F1318", Surface = "#1A2029", DrawerBackground = "#151A21",
            TextPrimary = "#E6EAF0", TextSecondary = "#9AA4B2", Divider = "#2A323D", LinesDefault = "#2A323D"
        },
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = UiOptions.FontStack(s.Font), FontSize = ".875rem" }
        },
        LayoutProperties = new LayoutProperties { DefaultBorderRadius = "6px", DrawerWidthLeft = "250px", DrawerWidthRight = "250px" }
    };
}

/// <summary>Menu chính: định nghĩa một chỗ, hiển thị được dạng dọc (trái/phải) hoặc ngang (trên/dưới).</summary>
public sealed record NavItem(string Href, string Title, string Icon, bool ExactMatch = false);
public sealed record NavGroup(string Key, string Title, string Icon, IReadOnlyList<NavItem> Items);

public static class NavModel
{
    public static readonly NavItem Home = new("/", "Tổng quan", Icons.Material.Outlined.Dashboard, true);

    /// <summary>Các nhóm menu mà người dùng có quyền thấy (nhóm rỗng bị bỏ).</summary>
    public static List<NavGroup> For(ICurrentUser me)
    {
        bool Has(string p) => me.HasPermission(p);
        var groups = new List<NavGroup>();
        void Add(string key, string title, string icon, params (bool Show, NavItem Item)[] items)
        {
            var list = items.Where(i => i.Show).Select(i => i.Item).ToList();
            if (list.Count > 0) groups.Add(new NavGroup(key, title, icon, list));
        }

        Add("residents", "Cư dân", Icons.Material.Outlined.People,
            (Has(Permissions.ResidentView) || Has(Permissions.ProjectManage), new("/apartments", "Căn hộ", Icons.Material.Outlined.MeetingRoom)),
            (Has(Permissions.ResidentView), new("/residents", "Cư dân", Icons.Material.Outlined.People)),
            (Has(Permissions.ResidentView), new("/vehicles", "Phương tiện", Icons.Material.Outlined.TwoWheeler)));
        Add("billing", "Phí & hoá đơn", Icons.Material.Outlined.ReceiptLong,
            (Has(Permissions.BillingView), new("/billing", "Kỳ phí", Icons.Material.Outlined.CalendarMonth, true)),
            (Has(Permissions.MeterRecord), new("/billing/meters", "Ghi chỉ số", Icons.Material.Outlined.WaterDrop)),
            (Has(Permissions.BillingView), new("/billing/invoices", "Hoá đơn", Icons.Material.Outlined.ReceiptLong)),
            (Has(Permissions.BillingView), new("/billing/payments", "Thanh toán", Icons.Material.Outlined.Payments)),
            (Has(Permissions.BillingView), new("/billing/debts", "Công nợ", Icons.Material.Outlined.AccountBalanceWallet)),
            (Has(Permissions.BillingView), new("/billing/schedule", "Bảng giá", Icons.Material.Outlined.PriceChange)));
        Add("services", "Dịch vụ cư dân", Icons.Material.Outlined.SupportAgent,
            (Has(Permissions.TicketView), new("/tickets", "Phản ánh - Yêu cầu", Icons.Material.Outlined.SupportAgent)),
            (Has(Permissions.AmenityManage), new("/amenities", "Tiện ích & đặt chỗ", Icons.Material.Outlined.Pool)),
            (Has(Permissions.NoticeManage), new("/notices", "Thông báo cư dân", Icons.Material.Outlined.Campaign)));
        Add("security", "An ninh", Icons.Material.Outlined.Shield,
            (Has(Permissions.SecurityDesk), new("/security/visits", "Khách ra vào", Icons.Material.Outlined.Badge)),
            (Has(Permissions.SecurityDesk), new("/security/parcels", "Bưu phẩm", Icons.Material.Outlined.Inventory2)));
        Add("operations", "Vận hành", Icons.Material.Outlined.Elevator,
            (Has(Permissions.OpsManage), new("/operations", "Thiết bị", Icons.Material.Outlined.Elevator, true)),
            (Has(Permissions.OpsManage), new("/operations/plans", "Lịch bảo trì", Icons.Material.Outlined.EventRepeat)));
        Add("reports", "Báo cáo", Icons.Material.Outlined.Insights,
            (true, new("/reports", "Báo cáo", Icons.Material.Outlined.Assessment, true)),
            (Has(Permissions.ReportDesign), new("/reports/designer", "Thiết kế báo cáo", Icons.Material.Outlined.Code)));
        Add("setup", "Thiết lập", Icons.Material.Outlined.Settings,
            (Has(Permissions.ProjectManage), new("/projects", "Dự án & toà nhà", Icons.Material.Outlined.Apartment)),
            (true, new("/catalog", "Danh mục", Icons.Material.Outlined.ListAlt)),
            (Has(Permissions.AdminUsers), new("/admin/users", "Nhân viên BQL", Icons.Material.Outlined.ManageAccounts)),
            (Has(Permissions.AdminRoles), new("/admin/roles", "Vai trò & quyền", Icons.Material.Outlined.AdminPanelSettings)),
            (Has(Permissions.AdminAudit), new("/admin/audit", "Nhật ký thao tác", Icons.Material.Outlined.History)),
            (true, new("/help", "Trợ giúp", Icons.Material.Outlined.HelpOutline)));
        return groups;
    }
}
