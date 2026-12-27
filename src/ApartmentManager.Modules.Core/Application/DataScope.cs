using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace ApartmentManager.Modules.Core.Application;

/// <summary>
/// Vùng dữ liệu theo toà nhà: nhân viên được phân công một số toà chỉ thấy và thao tác căn hộ (và dữ liệu
/// gắn với căn hộ: cư dân, xe, hoá đơn, phản ánh, khách...) thuộc các toà đó.
/// Không phân công toà nào = làm việc với mọi toà của dự án.
/// </summary>
public static class DataScope
{
    public const string OutOfScope = "Dữ liệu thuộc toà nhà bạn không được phân công.";

    /// <summary>Toà được phép (null = không giới hạn).</summary>
    public static Guid[]? Buildings(this ICurrentUser me) => me.IsResident ? null : me.BuildingScope?.ToArray();

    /// <summary>Truy vấn Id căn hộ trong vùng dữ liệu, dùng trong Where(x => ids.Contains(x.ApartmentId)). Null = không giới hạn.</summary>
    public static IQueryable<Guid>? ApartmentIds(this IAppDb db, ICurrentUser me) =>
        me.Buildings() is { } b ? db.Set<Apartment>().Where(a => b.Contains(a.BuildingId)).Select(a => a.Id) : null;

    /// <summary>Lọc căn hộ theo toà được phân công.</summary>
    public static IQueryable<Apartment> InBuildings(this IQueryable<Apartment> q, ICurrentUser me) =>
        me.Buildings() is { } b ? q.Where(a => b.Contains(a.BuildingId)) : q;

    /// <summary>Lọc toà theo toà được phân công.</summary>
    public static IQueryable<Building> InBuildings(this IQueryable<Building> q, ICurrentUser me) =>
        me.Buildings() is { } b ? q.Where(x => b.Contains(x.Id)) : q;

    /// <summary>Lọc danh sách theo căn hộ trong vùng dữ liệu.</summary>
    public static IQueryable<T> InScope<T>(this IQueryable<T> q, IAppDb db, ICurrentUser me, System.Linq.Expressions.Expression<Func<T, Guid>> apartmentId)
    {
        if (db.ApartmentIds(me) is not { } ids) return q;
        // x => ids.Contains(apartmentId(x))
        var x = apartmentId.Parameters[0];
        var contains = System.Linq.Expressions.Expression.Call(typeof(Queryable), nameof(Queryable.Contains), [typeof(Guid)], ids.Expression, apartmentId.Body);
        return q.Where(System.Linq.Expressions.Expression.Lambda<Func<T, bool>>(contains, x));
    }

    /// <summary>Như <see cref="InScope{T}"/> cho dữ liệu có thể không gắn căn hộ (phản ánh khu vực chung vẫn thấy).</summary>
    public static IQueryable<T> InScopeOrShared<T>(this IQueryable<T> q, IAppDb db, ICurrentUser me, System.Linq.Expressions.Expression<Func<T, Guid?>> apartmentId)
    {
        if (db.ApartmentIds(me) is not { } ids) return q;
        var x = apartmentId.Parameters[0];
        var isNull = System.Linq.Expressions.Expression.Equal(apartmentId.Body, System.Linq.Expressions.Expression.Constant(null, typeof(Guid?)));
        var value = System.Linq.Expressions.Expression.Property(apartmentId.Body, nameof(Nullable<Guid>.Value));
        var contains = System.Linq.Expressions.Expression.Call(typeof(Queryable), nameof(Queryable.Contains), [typeof(Guid)], ids.Expression, value);
        return q.Where(System.Linq.Expressions.Expression.Lambda<Func<T, bool>>(System.Linq.Expressions.Expression.OrElse(isNull, contains), x));
    }

    /// <summary>Báo lỗi nếu căn hộ nằm ngoài vùng dữ liệu (dùng khi mở chi tiết / thao tác theo Id).</summary>
    public static async Task EnsureApartmentAsync(this IAppDb db, ICurrentUser me, Guid? apartmentId, CancellationToken ct = default)
    {
        if (apartmentId is not { } id || me.Buildings() is not { } b) return;
        if (!await db.Set<Apartment>().AnyAsync(a => a.Id == id && b.Contains(a.BuildingId), ct))
            throw new ForbiddenException(OutOfScope);
    }

    /// <summary>Thao tác áp dụng cho cả dự án (lập / phát hành / khoá sổ kỳ phí): không cho tài khoản bị giới hạn toà.</summary>
    public static void RequireAllBuildings(this ICurrentUser me)
    {
        if (me.Buildings() is not null) throw new ForbiddenException("Thao tác áp dụng cho toàn dự án; tài khoản chỉ được phân công một số toà không thực hiện được.");
    }

    public static void EnsureBuilding(this ICurrentUser me, Guid? buildingId)
    {
        if (buildingId is { } id && me.Buildings() is { } b && !b.Contains(id)) throw new ForbiddenException(OutOfScope);
    }
}
