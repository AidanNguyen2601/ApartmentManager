using ApartmentManager.SharedKernel;

namespace ApartmentManager.Modules.Core.Domain;

// ======================= NGƯỜI DÙNG & PHÂN QUYỀN (schema core) =======================

public enum UserKind { Staff = 0, Resident = 1 }

public class AppUser : Entity
{
    public UserKind Kind { get; set; }
    /// <summary>Dự án đang làm việc gần nhất (nhân viên).</summary>
    public Guid? LastProjectId { get; set; }
    public List<UserProject> Projects { get; set; } = [];
    public string UserName { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Email { get; set; }
    public string? Phone { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public string PasswordHash { get; set; } = "";
    public string? EmployeeCode { get; set; }
    public Guid? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public Guid? PositionId { get; set; }
    public Position? Position { get; set; }
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; }
    public DateTime? LastLoginAt { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public int FailedLoginCount { get; set; }
    public DateTime? LockedUntil { get; set; }
    /// <summary>Tăng khi đổi mật khẩu / khoá tài khoản để vô hiệu phiên đăng nhập cũ.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public int SecurityStamp { get; set; }
    public List<UserRole> Roles { get; set; } = [];
    /// <summary>Quyền cấp thêm riêng cho người này (ngoài quyền của vai trò).</summary>
    public List<string> ExtraPermissions { get; set; } = [];
    /// <summary>Quyền bị chặn riêng cho người này (kể cả khi vai trò có).</summary>
    public List<string> DeniedPermissions { get; set; } = [];
    /// <summary>Toà nhà được phân công. Trong một dự án: không phân công toà nào = làm việc với mọi toà của dự án.</summary>
    public List<UserBuilding> Buildings { get; set; } = [];
}

public class AppRole : Entity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool IsSystem { get; set; }
    public List<string> Permissions { get; set; } = [];
}

/// <summary>Giới hạn vùng dữ liệu: nhân viên chỉ làm việc với các toà này (trong dự án của toà).</summary>
public class UserBuilding
{
    public Guid UserId { get; set; }
    public Guid BuildingId { get; set; }
    public Building? Building { get; set; }
}

/// <summary>Nhân viên được phân công làm việc ở dự án nào.</summary>
public class UserProject
{
    public Guid UserId { get; set; }
    public Guid ProjectId { get; set; }
    public Project? Project { get; set; }
}

public class UserRole
{
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public AppRole? Role { get; set; }
}

[NotAudited]
public class Notification : Entity
{
    public Guid UserId { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? Link { get; set; }
    public string? Module { get; set; }
    public string? DedupKey { get; set; }
    public DateTime? ReadAt { get; set; }
}

/// <summary>File đính kèm dùng chung cho mọi phân hệ (văn bản, hợp đồng, cuộc họp, bài viết...).</summary>
public class Attachment : Entity
{
    public string OwnerType { get; set; } = "";
    public Guid OwnerId { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "application/octet-stream";
    public long Size { get; set; }
    public string StorageKey { get; set; } = "";
    /// <summary>Phân loại trong đối tượng, ví dụ: "main" (bản chính), "draft", "minutes", "cover".</summary>
    public string? Category { get; set; }
}

/// <summary>Điện thoại của cư dân đã đăng ký nhận thông báo đẩy (một tài khoản có thể có nhiều máy).</summary>
[NotAudited]
public class DeviceToken
{
    /// <summary>Mã thiết bị do Firebase cấp (khoá chính).</summary>
    public string Token { get; set; } = "";
    public Guid UserId { get; set; }
    /// <summary>android / ios.</summary>
    public string Platform { get; set; } = "";
    /// <summary>Ngôn ngữ app trên máy đó (vi / en) để gửi đúng ngôn ngữ.</summary>
    public string Lang { get; set; } = "vi";
    public DateTime CreatedAt { get; set; }
    public DateTime LastSeenAt { get; set; }
}

/// <summary>Cấu hình riêng của từng người dùng (giao diện, bố cục lưới...), lưu dạng JSON theo khoá.</summary>
[NotAudited]
public class UserPreference
{
    public Guid UserId { get; set; }
    public string Key { get; set; } = "";
    public string Value { get; set; } = "{}";
    public DateTime UpdatedAt { get; set; }
}

/// <summary>Loại thao tác trong nhật ký: thay đổi dữ liệu (tự ghi khi lưu) và phiên đăng nhập.</summary>
public static class AuditActions
{
    public const string Added = "Added";
    public const string Modified = "Modified";
    public const string Deleted = "Deleted";
    public const string Login = "Login";
    public const string LoginFailed = "LoginFailed";
    public const string Logout = "Logout";

    public static string Text(string action) => action switch
    {
        Added => "Thêm", Modified => "Sửa", Deleted => "Xoá",
        Login => "Đăng nhập", LoginFailed => "Đăng nhập sai", Logout => "Đăng xuất",
        _ => action
    };
}

[NotAudited]
public class AuditEntry
{
    public long Id { get; set; }
    public DateTime At { get; set; }
    public Guid? UserId { get; set; }
    public string? UserName { get; set; }
    public string Action { get; set; } = "";      // Added / Modified / Deleted
    public string EntityType { get; set; } = "";
    public string EntityId { get; set; } = "";
    public string? Changes { get; set; }          // JSON
}

// ======================= DANH MỤC (schema catalog) =======================

public class Department : Entity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public Guid? ParentId { get; set; }
    public Department? Parent { get; set; }
    public Guid? HeadUserId { get; set; }
    public string? Phone { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Position : Entity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int Level { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Các loại danh mục đơn giản (mã + tên) dùng chung cho các phân hệ.</summary>
/// <summary>Danh mục dùng chung (mã + tên).</summary>
public enum CatalogCategory
{
    TicketCategory = 1,       // Loại phản ánh: điện, nước, vệ sinh, an ninh...
    NoticeCategory = 2,       // Loại thông báo: chung, cắt điện nước, bảo trì, sự kiện
    AssetCategory = 3,        // Nhóm thiết bị: thang máy, PCCC, bơm, máy phát...
    VisitPurpose = 4,         // Mục đích khách đến
    Relation = 5,             // Quan hệ với chủ hộ
}

public class CatalogItem : Entity
{
    public CatalogCategory Category { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public enum PartnerKind { Customer = 0, Supplier = 1, Both = 2, Other = 3 }

public class Partner : Entity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public PartnerKind Kind { get; set; }
    public string? TaxCode { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Representative { get; set; }
    public string? BankAccount { get; set; }
    public bool IsActive { get; set; } = true;
}

// ======================= DỰ ÁN · TOÀ · CĂN HỘ =======================

/// <summary>Dự án chung cư do công ty quản lý. Dữ liệu nghiệp vụ tách biệt theo dự án.</summary>
public class Project : Entity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Address { get; set; }
    public string? Investor { get; set; }              // chủ đầu tư
    public string? Hotline { get; set; }
    public string? Email { get; set; }
    // Tài khoản nhận tiền phí (in mã VietQR trên hoá đơn)
    public string? BankBin { get; set; }               // mã BIN ngân hàng (VD 970436 = Vietcombank)
    public string? BankName { get; set; }
    public string? BankAccountNo { get; set; }
    public string? BankAccountName { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Building : Entity
{
    public Guid ProjectId { get; set; }
    public Project? Project { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int Floors { get; set; }
    public int SortOrder { get; set; }
}

public enum ApartmentType { Apartment = 0, Duplex = 1, Penthouse = 2, Shophouse = 3, Office = 4 }
public enum ApartmentStatus { Vacant = 0, Occupied = 1, Rented = 2, Renovating = 3 }

public class Apartment : Entity
{
    public Guid ProjectId { get; set; }
    public Guid BuildingId { get; set; }
    public Building? Building { get; set; }
    public string Code { get; set; } = "";              // A-12.05
    public int Floor { get; set; }
    public decimal Area { get; set; }                   // m² thông thuỷ, dùng tính phí quản lý
    public ApartmentType Type { get; set; }
    public ApartmentStatus Status { get; set; }
    public DateOnly? HandoverDate { get; set; }
    public string? Note { get; set; }
}

public class SystemSetting
{
    public string Key { get; set; } = "";
    public string? Value { get; set; }
}
