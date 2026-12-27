using System.Text.Json;
using System.Text.RegularExpressions;

namespace ApartmentManager.Web.Components.Shared;

/// <summary>Đổi một dòng nhật ký (JSON kỹ thuật) thành chữ dễ đọc cho BQL.</summary>
public static partial class AuditText
{
    public sealed record Change(string Field, string? From, string? To);

    private static readonly Dictionary<string, string> Entities = new()
    {
        ["Amenity"] = "Tiện ích", ["Apartment"] = "Căn hộ", ["ApartmentMember"] = "Nhân khẩu", ["AppRole"] = "Vai trò",
        ["AppUser"] = "Tài khoản", ["Asset"] = "Thiết bị", ["Attachment"] = "File đính kèm", ["BillingPeriod"] = "Kỳ phí",
        ["Booking"] = "Đặt tiện ích", ["Building"] = "Toà nhà", ["CatalogItem"] = "Danh mục", ["Department"] = "Bộ phận",
        ["FeeSchedule"] = "Bảng giá", ["Invoice"] = "Hoá đơn", ["InvoiceLine"] = "Dòng hoá đơn", ["MaintenanceLog"] = "Nhật ký bảo trì",
        ["MaintenancePlan"] = "Kế hoạch bảo trì", ["MeterReading"] = "Chỉ số điện nước", ["Notice"] = "Thông báo cư dân",
        ["Parcel"] = "Bưu phẩm", ["Partner"] = "Đối tác", ["Payment"] = "Thanh toán", ["Position"] = "Chức vụ", ["Project"] = "Dự án",
        ["Resident"] = "Cư dân", ["SystemSetting"] = "Cấu hình", ["Ticket"] = "Phản ánh", ["TicketComment"] = "Trao đổi phản ánh",
        ["UserProject"] = "Phân công dự án", ["UserRole"] = "Gán vai trò", ["Vehicle"] = "Phương tiện", ["Visit"] = "Khách ra vào",
    };

    private static readonly Dictionary<string, string> Fields = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Name"] = "Tên", ["FullName"] = "Họ tên", ["Code"] = "Mã", ["Title"] = "Tiêu đề", ["Status"] = "Trạng thái", ["Note"] = "Ghi chú",
        ["Phone"] = "Điện thoại", ["Email"] = "Email", ["Amount"] = "Số tiền", ["Total"] = "Tổng tiền", ["Paid"] = "Đã thu",
        ["DueDate"] = "Hạn", ["Period"] = "Kỳ", ["Area"] = "Diện tích", ["Floor"] = "Tầng", ["Type"] = "Loại", ["IsActive"] = "Đang hoạt động",
        ["Description"] = "Mô tả", ["Content"] = "Nội dung", ["Priority"] = "Ưu tiên", ["AssigneeId"] = "Người xử lý", ["Rating"] = "Đánh giá",
        ["Plate"] = "Biển số", ["CardNo"] = "Số thẻ", ["PasswordHash"] = "Mật khẩu", ["UserName"] = "Tên đăng nhập", ["Permissions"] = "Quyền",
        ["LockedUntil"] = "Khoá đến", ["MustChangePassword"] = "Phải đổi mật khẩu", ["Method"] = "Hình thức", ["Reference"] = "Mã giao dịch",
        ["PreviousIndex"] = "Chỉ số cũ", ["CurrentIndex"] = "Chỉ số mới", ["Quantity"] = "Số lượng", ["UnitPrice"] = "Đơn giá",
        ["IsPublished"] = "Đã phát hành", ["PublishedAt"] = "Phát hành lúc", ["IsPinned"] = "Ghim", ["StartDate"] = "Từ ngày", ["EndDate"] = "Đến ngày",
        ["kenh"] = "Kênh", ["lyDo"] = "Lý do",
    };

    public static string Entity(string type) => Entities.TryGetValue(type, out var v) ? v : type;

    public static string Field(string name) =>
        Fields.TryGetValue(name, out var v) ? v : CamelSplit().Replace(name, " $1").Trim();

    public static List<Change> Parse(string? json, string action)
    {
        var list = new List<Change>();
        if (string.IsNullOrWhiteSpace(json)) return list;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return list;
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                if (p.Name is "Id" or "ProjectId" or "TenantId") continue;
                var v = p.Value;
                if (v.ValueKind == JsonValueKind.Object && v.TryGetProperty("from", out var f) && v.TryGetProperty("to", out var t))
                    list.Add(new Change(Field(p.Name), Text(f), Text(t)));
                else if (action == "Deleted")
                    list.Add(new Change(Field(p.Name), Text(v), null));
                else
                    list.Add(new Change(Field(p.Name), null, Text(v)));
            }
        }
        catch (JsonException) { list.Add(new Change("Dữ liệu", null, json)); }
        return list;
    }

    private static string? Text(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.True => "Có",
        JsonValueKind.False => "Không",
        JsonValueKind.String => FormatString(e.GetString()),
        JsonValueKind.Array => string.Join(", ", e.EnumerateArray().Select(Text)),
        _ => e.ToString()
    };

    private static string? FormatString(string? s)
    {
        if (s is null) return null;
        // Thời điểm UTC dạng ISO → giờ Việt Nam
        if (s.Length >= 19 && s[4] == '-' && s[10] == 'T' && DateTime.TryParse(s, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var d))
            return Fmt.DT(d);
        return s.Length > 200 ? s[..200] + "…" : s;
    }

    [GeneratedRegex("(?<=[a-z])([A-Z])")]
    private static partial Regex CamelSplit();
}
