using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace ApartmentManager.SharedKernel;

/// <summary>Entity gốc: khoá Guid v7 (tăng dần theo thời gian, tốt cho index PostgreSQL) + thông tin audit.</summary>
public abstract class Entity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public DateTime CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
}

/// <summary>Entity không ghi nhật ký thay đổi (bảng ghi nhiều: lượt xem, thông báo...).</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class NotAuditedAttribute : Attribute;

/// <summary>Người dùng của request / phiên Blazor hiện tại. Job nền: IsAuthenticated = false.</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }
    string? UserName { get; }
    string? FullName { get; }
    Guid? DepartmentId { get; }
    bool IsAuthenticated { get; }
    IReadOnlySet<string> Permissions { get; }
    bool HasPermission(string permission);
    /// <summary>Dự án đang làm việc (nhân viên BQL chọn trên thanh trên cùng).</summary>
    Guid? ProjectId { get; }
    /// <summary>Tài khoản cư dân (đăng nhập app) — chỉ truy cập căn hộ của mình.</summary>
    bool IsResident { get; }
    /// <summary>Vùng dữ liệu theo toà trong dự án hiện tại: null = mọi toà; có giá trị = chỉ các toà này.</summary>
    IReadOnlyList<Guid>? BuildingScope { get; }
    /// <summary>Nhân viên được làm việc với dự án này không.</summary>
    bool CanAccessProject(Guid projectId);
}

public static class CurrentUserExtensions
{
    public static Guid RequireUserId(this ICurrentUser user) =>
        user.UserId ?? throw new ForbiddenException("Bạn cần đăng nhập.");

    public static void Require(this ICurrentUser user, string permission)
    {
        if (!user.HasPermission(permission)) throw new ForbiddenException();
    }

    /// <summary>Dự án hiện tại của nhân viên; lỗi nếu chưa chọn hoặc không có quyền.</summary>
    public static Guid RequireProject(this ICurrentUser user)
    {
        var p = user.ProjectId ?? throw new AppException("Chưa chọn dự án. Chọn dự án ở thanh trên cùng.");
        if (!user.CanAccessProject(p)) throw new ForbiddenException("Bạn không được phân quyền dự án này.");
        return p;
    }
}

public interface IClock
{
    DateTime UtcNow { get; }
    /// <summary>Ngày hiện tại theo giờ Việt Nam (UTC+7).</summary>
    DateOnly Today { get; }
}

/// <summary>DbContext dùng chung cho các phân hệ (một database, mỗi phân hệ một schema).</summary>
public interface IAppDb : IAsyncDisposable, IDisposable
{
    DbSet<T> Set<T>() where T : class;
    DatabaseFacade Database { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

/// <summary>Tạo DbContext cho từng thao tác — an toàn cho Blazor Server (nhiều thao tác song song trong một phiên).</summary>
public interface IAppDbFactory
{
    IAppDb Create();
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string hash, string password);
}

public interface IEmailSender
{
    bool IsConfigured { get; }
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default);
}

/// <summary>Một thiết bị nhận thông báo đẩy: mã thiết bị (FCM token) + ngôn ngữ app trên máy đó.</summary>
public sealed record PushTarget(string Token, string Lang);

/// <summary>Nội dung thông báo đẩy (tiêu đề, nội dung gốc tiếng Việt; bên gửi tự dịch theo ngôn ngữ từng máy).</summary>
public sealed record PushMessage(string Title, string Body, string? Link, string? Module);

/// <summary>Gửi thông báo đẩy về điện thoại (Firebase Cloud Messaging). Chưa cấu hình thì <see cref="IsConfigured"/> = false.</summary>
public interface IPushSender
{
    bool IsConfigured { get; }
    /// <returns>Các mã thiết bị không còn hợp lệ (app đã gỡ / mã hết hạn) để xoá khỏi danh sách.</returns>
    Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<PushTarget> targets, PushMessage message, CancellationToken ct = default);
}

/// <summary>Lưu file. Bản hiện tại lưu đĩa cục bộ (volume Docker); có thể thay bằng MinIO/S3.</summary>
public interface IFileStorage
{
    Task<string> SaveAsync(Stream content, string folder, string fileName, CancellationToken ct = default);
    Task<Stream?> OpenReadAsync(string key, CancellationToken ct = default);
    Task DeleteAsync(string key, CancellationToken ct = default);
}

/// <summary>Thông báo trong ứng dụng (chuông, app mobile) và email (nếu cấu hình SMTP).</summary>
public interface INotificationService
{
    /// <param name="dedupKey">Nếu có: không gửi lại thông báo trùng khoá cho cùng người nhận (dùng cho job nhắc việc).</param>
    Task NotifyAsync(IEnumerable<Guid> userIds, string title, string message, string? link = null,
        string? module = null, string? dedupKey = null, bool sendEmail = false, CancellationToken ct = default);
}

/// <summary>Tra cứu người dùng / phòng ban cho các phân hệ nghiệp vụ.</summary>
public interface IDirectory
{
    Task<IReadOnlyList<Guid>> StaffWithPermissionAsync(Guid projectId, string permission, CancellationToken ct = default);
                    Task<Dictionary<Guid, string>> NamesAsync(IEnumerable<Guid> userIds, CancellationToken ct = default);
}

/// <summary>Đếm việc cần làm của người dùng, hiển thị trên trang chủ và app mobile.</summary>
public interface IDashboardContributor
{
    Task<IEnumerable<DashboardItem>> GetAsync(Guid projectId, CancellationToken ct);
}

/// <summary>Khoản phí phát sinh từ phân hệ khác (gửi xe, tiện ích...) đưa vào hoá đơn tháng.</summary>
public sealed record BillableCharge(Guid ApartmentId, string FeeCode, string Description, decimal Quantity, decimal UnitPrice, string? SourceRef = null)
{
    public decimal Amount => Math.Round(Quantity * UnitPrice, 0);
}

public interface IBillableSource
{
    /// <summary>Các khoản phí của dự án trong kỳ (period = yyyyMM).</summary>
    Task<IReadOnlyList<BillableCharge>> GetChargesAsync(IAppDb db, Guid projectId, int period, CancellationToken ct);
}

/// <summary>Cư dân (tài khoản app) truy cập căn hộ nào: phân hệ Cư dân cung cấp.</summary>
public interface IResidentAccess
{
    Task<IReadOnlyList<Guid>> MyApartmentIdsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> UserIdsOfApartmentsAsync(IEnumerable<Guid> apartmentIds, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> UserIdsOfProjectAsync(Guid projectId, IEnumerable<Guid>? buildingIds = null, CancellationToken ct = default);
}

public sealed record DashboardItem(string Module, string Label, int Count, string Link, string Severity = "info");

/// <summary>Job nền chạy định kỳ (nhắc hạn xử lý văn bản, hợp đồng sắp hết hạn, nhắc họp...).</summary>
public interface IScheduledJob
{
    string Name { get; }
    TimeSpan Interval { get; }
    Task RunAsync(CancellationToken ct);
}
