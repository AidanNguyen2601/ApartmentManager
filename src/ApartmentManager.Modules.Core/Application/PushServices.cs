using System.Threading.Channels;
using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ApartmentManager.Modules.Core.Application;

/// <summary>Một lượt thông báo đẩy: gửi cùng nội dung tới mọi máy của các người nhận.</summary>
public sealed record PushJob(IReadOnlyList<Guid> UserIds, PushMessage Message);

/// <summary>
/// Hàng đợi thông báo đẩy: <see cref="NotificationService"/> đưa vào ngay sau khi lưu thông báo,
/// dịch vụ chạy nền lấy ra gửi — thao tác của người dùng không phải chờ Firebase.
/// </summary>
public sealed class PushQueue
{
    private readonly Channel<PushJob> _channel = Channel.CreateBounded<PushJob>(
        new BoundedChannelOptions(10_000) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    public bool Enqueue(PushJob job) => _channel.Writer.TryWrite(job);
    public ChannelReader<PushJob> Reader => _channel.Reader;
}

/// <summary>Đăng ký / huỷ điện thoại nhận thông báo đẩy của người đang đăng nhập (app cư dân).</summary>
public sealed class DeviceService(IAppDbFactory dbf, ICurrentUser me, IClock clock)
{
    public const int MaxTokenLength = 512;

    public async Task RegisterAsync(string? token, string? platform, string? lang, CancellationToken ct = default)
    {
        var uid = me.RequireUserId();
        token = (token ?? "").Trim();
        if (token.Length is 0 or > MaxTokenLength) throw new ValidationException("Mã điện thoại nhận thông báo không hợp lệ.");
        var os = string.Equals(platform?.Trim(), "ios", StringComparison.OrdinalIgnoreCase) ? "ios" : "android";
        var language = lang?.Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase) == true ? "en" : "vi";
        var now = clock.UtcNow;
        await using var db = dbf.Create();
        var row = await db.Set<DeviceToken>().FirstOrDefaultAsync(x => x.Token == token, ct);
        if (row is null)
            db.Set<DeviceToken>().Add(new DeviceToken { Token = token, UserId = uid, Platform = os, Lang = language, CreatedAt = now, LastSeenAt = now });
        else
        {
            // Cùng một máy đăng nhập tài khoản khác → máy chuyển sang người mới (người cũ không nhận nữa)
            row.UserId = uid; row.Platform = os; row.Lang = language; row.LastSeenAt = now;
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Đăng xuất trên máy: thôi nhận thông báo đẩy ở máy này.</summary>
    public async Task UnregisterAsync(string? token, CancellationToken ct = default)
    {
        var uid = me.RequireUserId();
        token = (token ?? "").Trim();
        if (token.Length == 0) return;
        await using var db = dbf.Create();
        await db.Set<DeviceToken>().Where(x => x.Token == token && x.UserId == uid).ExecuteDeleteAsync(ct);
    }
}

/// <summary>Gửi một lượt thông báo đẩy tới mọi máy của các người nhận (tài khoản còn hoạt động); xoá mã máy không còn hợp lệ.</summary>
public sealed class PushDelivery(IAppDbFactory dbf, IPushSender sender, ILogger<PushDelivery> log)
{
    public async Task DeliverAsync(PushJob job, CancellationToken ct = default)
    {
        if (!sender.IsConfigured || job.UserIds.Count == 0) return;
        var ids = job.UserIds.ToArray();
        await using var db = dbf.Create();
        var rows = await db.Set<DeviceToken>().AsNoTracking()
            .Where(d => ids.Contains(d.UserId) && db.Set<AppUser>().Any(u => u.Id == d.UserId && u.IsActive))
            .Select(d => new { d.Token, d.Lang })
            .ToListAsync(ct);
        if (rows.Count == 0) return;

        var invalid = await sender.SendAsync(rows.Select(r => new PushTarget(r.Token, r.Lang)).ToList(), job.Message, ct);
        if (invalid.Count > 0)
        {
            var dead = invalid.ToArray();
            await db.Set<DeviceToken>().Where(d => dead.Contains(d.Token)).ExecuteDeleteAsync(ct);
            log.LogInformation("Xoá {Count} mã thiết bị không còn hợp lệ", dead.Length);
        }
    }
}

/// <summary>Mặc định khi chưa cấu hình Firebase: không gửi gì.</summary>
public sealed class NoPushSender : IPushSender
{
    public bool IsConfigured => false;
    public Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<PushTarget> targets, PushMessage message, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<string>>([]);
}
