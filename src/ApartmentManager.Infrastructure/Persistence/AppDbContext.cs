using System.Reflection;
using System.Text.Json;
using ApartmentManager.Modules.Amenities;
using ApartmentManager.Modules.Billing;
using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.Modules.Core.Persistence;
using ApartmentManager.Modules.Helpdesk;
using ApartmentManager.Modules.Notices;
using ApartmentManager.Modules.Operations;
using ApartmentManager.Modules.Residents;
using ApartmentManager.Modules.Security;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Design;

namespace ApartmentManager.Infrastructure.Persistence;

/// <summary>Một DbContext cho toàn hệ thống; mỗi phân hệ một schema PostgreSQL (core, resident, billing, helpdesk, amenity, notice, security, ops).</summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser? currentUser = null) : DbContext(options), IAppDb
{
    private static readonly HashSet<string> SensitiveProps = ["PasswordHash", "SecurityStamp", "IdNumber"];
    // Trường thay đổi mỗi lần đăng nhập / đổi dự án: đã có dòng nhật ký "Đăng nhập" riêng, không ghi thêm
    private static readonly HashSet<string> NoiseProps = ["LastLoginAt", "FailedLoginCount", "LastProjectId"];

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.HasPostgresExtension("unaccent");
        mb.HasPostgresExtension("btree_gist");
        CoreModel.Configure(mb);
        ResidentsModel.Configure(mb);
        BillingModel.Configure(mb);
        HelpdeskModel.Configure(mb);
        AmenitiesModel.Configure(mb);
        NoticesModel.Configure(mb);
        SecurityModel.Configure(mb);
        OperationsModel.Configure(mb);
        ApartmentManager.Modules.Reports.ReportsModel.Configure(mb);

        // Id Guid v7 do ứng dụng sinh: khai báo "không tự sinh" để EF coi đối tượng con mới (thêm qua navigation) là Added, không phải Modified
        foreach (var et in mb.Model.GetEntityTypes())
            if (et.FindPrimaryKey()?.Properties is [{ ClrType: var t } single] && t == typeof(Guid))
                single.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
    }

    public override async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var uid = currentUser?.UserId;
        foreach (var e in ChangeTracker.Entries<Entity>())
        {
            if (e.State == EntityState.Added)
            {
                if (e.Entity.CreatedAt == default) e.Entity.CreatedAt = now;
                e.Entity.CreatedBy ??= uid;
            }
            else if (e.State == EntityState.Modified)
            {
                e.Entity.UpdatedAt = now;
                e.Entity.UpdatedBy = uid ?? e.Entity.UpdatedBy;
            }
        }

        var audits = BuildAudit(now, uid);
        if (audits.Count > 0) Set<AuditEntry>().AddRange(audits);
        return await base.SaveChangesAsync(ct);
    }

    private List<AuditEntry> BuildAudit(DateTime now, Guid? uid)
    {
        var list = new List<AuditEntry>();
        foreach (var e in ChangeTracker.Entries().Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            var type = e.Metadata.ClrType;
            if (type == typeof(AuditEntry) || type.GetCustomAttribute<NotAuditedAttribute>() is not null) continue;
            var changes = new Dictionary<string, object?>();
            foreach (var p in e.Properties)
            {
                var name = p.Metadata.Name;
                if (name is nameof(Entity.CreatedAt) or nameof(Entity.UpdatedAt) or nameof(Entity.CreatedBy) or nameof(Entity.UpdatedBy) || NoiseProps.Contains(name)) continue;
                if (e.State == EntityState.Modified && !p.IsModified) continue;
                if (e.State == EntityState.Modified && Equals(p.OriginalValue, p.CurrentValue)) continue;
                var value = SensitiveProps.Contains(name) ? "***" : (e.State == EntityState.Deleted ? p.OriginalValue : p.CurrentValue);
                changes[name] = e.State == EntityState.Modified ? new { from = SensitiveProps.Contains(name) ? "***" : p.OriginalValue, to = value } : value;
            }
            if (e.State == EntityState.Modified && changes.Count == 0) continue;
            list.Add(new AuditEntry
            {
                At = now, UserId = uid, UserName = currentUser?.UserName, Action = e.State.ToString(), EntityType = type.Name,
                EntityId = KeyOf(e), Changes = JsonSerializer.Serialize(changes)
            });
        }
        return list;
    }

    private static string KeyOf(EntityEntry e) =>
        string.Join(",", e.Metadata.FindPrimaryKey()?.Properties.Select(p => e.Property(p.Name).CurrentValue?.ToString()) ?? []);

    Task<int> IAppDb.SaveChangesAsync(CancellationToken ct) => SaveChangesAsync(ct);
}

public sealed class AppDbFactory(DbContextOptions<AppDbContext> options, ICurrentUser currentUser) : IAppDbFactory
{
    public IAppDb Create() => new AppDbContext(options, currentUser);
}

public static class DbOptions
{
    public static DbContextOptions<AppDbContext> Build(string connectionString) =>
        Configure(new DbContextOptionsBuilder<AppDbContext>(), connectionString).Options;

    public static DbContextOptionsBuilder<AppDbContext> Configure(DbContextOptionsBuilder<AppDbContext> b, string connectionString) =>
        b.UseNpgsql(connectionString, o => o.MigrationsHistoryTable("__ef_migrations", "core"))
         .UseSnakeCaseNamingConvention();
}

/// <summary>Cho lệnh dotnet ef migrations.</summary>
public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(DbOptions.Build(Environment.GetEnvironmentVariable("APARTMENT_DB") ?? "Host=localhost;Database=apartment_manager;Username=postgres;Password=postgres"));
}
