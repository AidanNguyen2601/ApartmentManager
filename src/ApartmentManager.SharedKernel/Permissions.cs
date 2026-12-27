namespace ApartmentManager.SharedKernel;

/// <summary>Mã quyền cho nhân viên Ban quản lý. Vai trò = tập mã quyền (Quản trị › Vai trò).
/// Quyền hiệu lực của một người = hợp quyền các vai trò + quyền cấp thêm − quyền bị chặn.</summary>
public static class Permissions
{
    public const string AdminUsers = "admin.users";
    public const string AdminRoles = "admin.roles";
    public const string AdminAudit = "admin.audit";
    public const string ProjectAll = "project.all";             // làm việc với mọi dự án
    public const string ProjectManage = "project.manage";       // dự án, toà, căn hộ
    public const string CatalogManage = "catalog.manage";       // danh mục dùng chung, phòng ban, chức vụ, đối tác

    public const string ResidentView = "resident.view";
    public const string ResidentManage = "resident.manage";     // cư dân, nhân khẩu, tài khoản app
    public const string ResidentDelete = "resident.delete";     // xoá nhân khẩu khỏi căn hộ
    public const string VehicleManage = "vehicle.manage";

    public const string BillingView = "billing.view";
    public const string BillingManage = "billing.manage";       // bảng giá, lập hoá đơn nháp, điều chỉnh
    public const string BillingIssue = "billing.issue";         // phát hành, huỷ hoá đơn, khoá sổ kỳ
    public const string BillingCollect = "billing.collect";     // ghi nhận / xác nhận thanh toán
    public const string MeterRecord = "meter.record";           // ghi chỉ số điện nước

    public const string TicketView = "ticket.view";
    public const string TicketManage = "ticket.manage";         // tiếp nhận, phân công
    public const string TicketHandle = "ticket.handle";         // kỹ thuật xử lý

    public const string AmenityManage = "amenity.manage";       // cấu hình tiện ích, đặt hộ
    public const string AmenityApprove = "amenity.approve";     // duyệt / từ chối / huỷ lượt đặt
    public const string NoticeManage = "notice.manage";         // soạn thông báo
    public const string NoticePublish = "notice.publish";       // đăng / lưu trữ thông báo
    public const string SecurityDesk = "security.desk";         // bảo vệ / lễ tân: khách, bưu phẩm
    public const string OpsManage = "ops.manage";               // thiết bị, bảo trì

    public const string ReportExport = "report.export";         // xuất dữ liệu báo cáo ra file
    public const string ReportDesign = "report.design";         // tạo / sửa báo cáo động bằng câu lệnh SQL

    /// <param name="Action">Nhãn cột trong ma trận quyền (Xem, Quản lý, Duyệt...).</param>
    public sealed record PermissionInfo(string Code, string Name, string Group, string Action);

    public static readonly IReadOnlyList<PermissionInfo> All =
    [
        new(AdminUsers, "Quản lý người dùng", "Quản trị", "Quản lý"),
        new(AdminRoles, "Quản lý vai trò & phân quyền", "Quản trị", "Quản lý"),
        new(AdminAudit, "Xem nhật ký thao tác", "Quản trị", "Xem"),
        new(ProjectAll, "Làm việc với tất cả dự án", "Quản trị", "Phạm vi"),
        new(ProjectManage, "Quản lý dự án, toà, căn hộ", "Dự án & danh mục", "Quản lý"),
        new(CatalogManage, "Quản lý danh mục, phòng ban, đối tác", "Dự án & danh mục", "Quản lý"),
        new(ResidentView, "Xem cư dân", "Cư dân", "Xem"),
        new(ResidentManage, "Thêm/sửa cư dân, nhân khẩu, tài khoản app", "Cư dân", "Thêm / sửa"),
        new(ResidentDelete, "Xoá nhân khẩu khỏi căn hộ", "Cư dân", "Xoá"),
        new(VehicleManage, "Quản lý xe & thẻ xe", "Cư dân", "Thêm / sửa"),
        new(BillingView, "Xem hoá đơn & công nợ", "Phí dịch vụ", "Xem"),
        new(BillingManage, "Bảng giá, lập hoá đơn nháp, điều chỉnh", "Phí dịch vụ", "Thêm / sửa"),
        new(BillingIssue, "Phát hành, huỷ hoá đơn, khoá sổ kỳ", "Phí dịch vụ", "Duyệt"),
        new(BillingCollect, "Thu tiền, xác nhận thanh toán", "Phí dịch vụ", "Duyệt"),
        new(MeterRecord, "Ghi chỉ số điện, nước", "Phí dịch vụ", "Thêm / sửa"),
        new(TicketView, "Xem phản ánh", "Phản ánh", "Xem"),
        new(TicketManage, "Tiếp nhận & phân công phản ánh", "Phản ánh", "Duyệt"),
        new(TicketHandle, "Xử lý phản ánh", "Phản ánh", "Thêm / sửa"),
        new(AmenityManage, "Cấu hình tiện ích, đặt hộ cư dân", "Tiện ích", "Thêm / sửa"),
        new(AmenityApprove, "Duyệt / từ chối / huỷ lượt đặt", "Tiện ích", "Duyệt"),
        new(NoticeManage, "Soạn thông báo cư dân", "Thông báo", "Thêm / sửa"),
        new(NoticePublish, "Đăng / lưu trữ thông báo", "Thông báo", "Duyệt"),
        new(SecurityDesk, "An ninh: khách ra vào, bưu phẩm", "An ninh", "Thêm / sửa"),
        new(OpsManage, "Thiết bị & bảo trì", "Vận hành", "Thêm / sửa"),
        new(ReportExport, "Xuất dữ liệu báo cáo ra file", "Báo cáo", "Xuất"),
        new(ReportDesign, "Tạo / sửa báo cáo động (SQL)", "Báo cáo", "Quản lý"),
    ];

    /// <summary>Quyền mới tách ra từ quyền cũ: vai trò đang có quyền cũ được cấp thêm quyền mới khi nâng cấp
    /// (giữ nguyên những gì người dùng làm được trước đó).</summary>
    public static readonly IReadOnlyDictionary<string, string> SplitFrom = new Dictionary<string, string>
    {
        [CatalogManage] = ProjectManage,
        [ResidentDelete] = ResidentManage,
        [BillingIssue] = BillingManage,
        [AmenityApprove] = AmenityManage,
        [NoticePublish] = NoticeManage,
        [ReportExport] = BillingView,
    };

    public static PermissionInfo? Find(string code) => All.FirstOrDefault(p => p.Code == code);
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
