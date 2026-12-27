using System.Text.Json;
using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace ApartmentManager.Modules.Core.Application;

/// <summary>Đọc / ghi cấu hình riêng của người đang đăng nhập (giao diện, bố cục lưới...).</summary>
public sealed class PreferenceService(IAppDbFactory dbf, ICurrentUser me)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Trả về cấu hình đã lưu, hoặc null nếu chưa có / không đọc được.</summary>
    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default) where T : class
    {
        if (me.UserId is not { } uid) return null;
        await using var db = dbf.Create();
        var raw = await db.Set<UserPreference>().AsNoTracking()
            .Where(x => x.UserId == uid && x.Key == key).Select(x => x.Value).FirstOrDefaultAsync(ct);
        if (raw is null) return null;
        try { return JsonSerializer.Deserialize<T>(raw, Json); }
        catch (JsonException) { return null; }   // cấu hình cũ không còn hợp lệ → dùng mặc định
    }

    public async Task SaveAsync<T>(string key, T value, CancellationToken ct = default)
    {
        var uid = me.RequireUserId();
        if (string.IsNullOrWhiteSpace(key) || key.Length > 100) throw new AppException("Khoá cấu hình không hợp lệ.");
        var json = JsonSerializer.Serialize(value, Json);
        await using var db = dbf.Create();
        var row = await db.Set<UserPreference>().FirstOrDefaultAsync(x => x.UserId == uid && x.Key == key, ct);
        if (row is null) db.Set<UserPreference>().Add(row = new UserPreference { UserId = uid, Key = key });
        row.Value = json;
        row.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Đọc / ghi cấu hình của một người dùng cụ thể (lúc đăng nhập, khi phiên chưa có người dùng hiện tại).</summary>
    public async Task<T?> GetForAsync<T>(Guid userId, string key, CancellationToken ct = default) where T : class
    {
        await using var db = dbf.Create();
        var raw = await db.Set<UserPreference>().AsNoTracking().Where(x => x.UserId == userId && x.Key == key).Select(x => x.Value).FirstOrDefaultAsync(ct);
        if (raw is null) return null;
        try { return JsonSerializer.Deserialize<T>(raw, Json); } catch (JsonException) { return null; }
    }

    public async Task SaveForAsync<T>(Guid userId, string key, T value, CancellationToken ct = default)
    {
        await using var db = dbf.Create();
        var row = await db.Set<UserPreference>().FirstOrDefaultAsync(x => x.UserId == userId && x.Key == key, ct);
        if (row is null) db.Set<UserPreference>().Add(row = new UserPreference { UserId = userId, Key = key });
        row.Value = JsonSerializer.Serialize(value, Json);
        row.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task ResetAsync(string key, CancellationToken ct = default)
    {
        var uid = me.RequireUserId();
        await using var db = dbf.Create();
        await db.Set<UserPreference>().Where(x => x.UserId == uid && x.Key == key).ExecuteDeleteAsync(ct);
    }
}
