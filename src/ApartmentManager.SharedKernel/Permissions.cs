namespace ApartmentManager.SharedKernel;

/// <summary>Mã quyền cho nhân viên Ban quản lý. Vai trò = tập mã quyền (Quản trị › Vai trò).</summary>
public static class Permissions
{
    public const string AdminUsers = "admin.users";
    public const string AdminRoles = "admin.roles";
    public const string AdminAudit = "admin.audit";
    public const string ProjectAll = "project.all";             // làm việc với mọi dự án
    public const string ProjectManage = "project.manage";       // dự án, toà, căn hộ, danh mục

    public const string ResidentView = "resident.view";
    public const string ResidentManage = "resident.manage";     // cư dân, nhân khẩu, tài khoản app
    public const string VehicleManage = "vehicle.manage";

    public const string BillingView = "billing.view";
    public const string BillingManage = "billing.manage";       // bảng giá, lập & phát hành hoá đơn
    public const string BillingCollect = "billing.collect";     // ghi nhận / xác nhận thanh toán
    public const string MeterRecord = "meter.record";           // ghi chỉ số điện nước

    public const string TicketView = "ticket.view";
    public const string TicketManage = "ticket.manage";         // tiếp nhận, phân công
    public const string TicketHandle = "ticket.handle";         // kỹ thuật xử lý

    public const string AmenityManage = "amenity.manage";
    public const string NoticeManage = "notice.manage";
    public const string SecurityDesk = "security.desk";         // bảo vệ / lễ tân: khách, bưu phẩm
    public const string OpsManage = "ops.manage";               // thiết bị, bảo trì

    public sealed record PermissionInfo(string Code, string Name, string Group);

    public static readonly IReadOnlyList<PermissionInfo> All =
    [
        new(AdminUsers, "Quản lý người dùng", "Quản trị"),
        new(AdminRoles, "Quản lý vai trò & phân quyền", "Quản trị"),
        new(AdminAudit, "Xem nhật ký hệ thống", "Quản trị"),
        new(ProjectAll, "Làm việc với tất cả dự án", "Quản trị"),
        new(ProjectManage, "Quản lý dự án, toà, căn hộ, danh mục", "Dự án"),
        new(ResidentView, "Xem cư dân", "Cư dân"),
        new(ResidentManage, "Quản lý cư dân & tài khoản app", "Cư dân"),
        new(VehicleManage, "Quản lý xe & thẻ xe", "Cư dân"),
        new(BillingView, "Xem hoá đơn & công nợ", "Phí dịch vụ"),
        new(BillingManage, "Bảng giá, lập & phát hành hoá đơn", "Phí dịch vụ"),
        new(BillingCollect, "Thu tiền, xác nhận thanh toán", "Phí dịch vụ"),
        new(MeterRecord, "Ghi chỉ số điện, nước", "Phí dịch vụ"),
        new(TicketView, "Xem phản ánh", "Phản ánh"),
        new(TicketManage, "Tiếp nhận & phân công phản ánh", "Phản ánh"),
        new(TicketHandle, "Xử lý phản ánh", "Phản ánh"),
        new(AmenityManage, "Quản lý tiện ích & duyệt đặt chỗ", "Tiện ích"),
        new(NoticeManage, "Đăng thông báo cư dân", "Thông báo"),
        new(SecurityDesk, "An ninh: khách ra vào, bưu phẩm", "An ninh"),
        new(OpsManage, "Thiết bị & bảo trì", "Vận hành"),
    ];
}

/// <summary>Loại đối tượng cho file đính kèm, thông báo.</summary>
public static class EntityTypes
{
    public const string Ticket = "ticket";
    public const string Notice = "notice";
    public const string Asset = "asset";
    public const string Resident = "resident";
    public const string Invoice = "invoice";
}

/// <summary>Kỳ thu dạng yyyyMM.</summary>
public static class Period
{
    public static int Of(DateOnly d) => d.Year * 100 + d.Month;
    public static int Of(int year, int month) => year * 100 + month;
    public static DateOnly Start(int period) => new(period / 100, period % 100, 1);
    public static DateOnly End(int period) => Start(period).AddMonths(1).AddDays(-1);
    public static int Previous(int period) => Of(Start(period).AddMonths(-1));
    public static string Text(int period) => $"{period % 100:00}/{period / 100}";
}

public static class TextUtil
{
    /// <summary>Bỏ dấu tiếng Việt, chữ thường — dùng cho tìm kiếm phía C#.</summary>
    public static string Normalize(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return string.Empty;
        var formD = s.Trim().ToLowerInvariant().Replace('đ', 'd').Normalize(System.Text.NormalizationForm.FormD);
        var sb = new System.Text.StringBuilder(formD.Length);
        foreach (var c in formD)
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        return sb.ToString().Normalize(System.Text.NormalizationForm.FormC);
    }

    public static string? Trim(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>Che số giấy tờ / tài khoản, chỉ giữ 4 ký tự cuối.</summary>
    public static string? Mask(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Length <= 4 ? s : new string('•', Math.Min(s.Length - 4, 8)) + s[^4..];
}
