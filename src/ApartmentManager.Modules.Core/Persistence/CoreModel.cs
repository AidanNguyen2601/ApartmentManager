using ApartmentManager.Modules.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace ApartmentManager.Modules.Core.Persistence;

public static class CoreModel
{
    public static void Configure(ModelBuilder mb)
    {
        mb.Entity<AppUser>(e =>
        {
            e.ToTable("users", "core");
            e.HasIndex(x => x.UserName).IsUnique();
            e.HasIndex(x => x.Email);
            e.Property(x => x.UserName).HasMaxLength(100);
            e.Property(x => x.FullName).HasMaxLength(200);
            e.Property(x => x.Email).HasMaxLength(200);
            e.Property(x => x.Phone).HasMaxLength(30);
            e.Property(x => x.EmployeeCode).HasMaxLength(30);
            e.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Position).WithMany().HasForeignKey(x => x.PositionId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(x => x.Roles).WithOne().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Projects).WithOne().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Buildings).WithOne().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<AppRole>(e =>
        {
            e.ToTable("roles", "core");
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(50);
            e.Property(x => x.Name).HasMaxLength(150);
        });
        mb.Entity<UserBuilding>(e =>
        {
            e.ToTable("user_buildings", "core");
            e.HasKey(x => new { x.UserId, x.BuildingId });
            e.HasOne(x => x.Building).WithMany().HasForeignKey(x => x.BuildingId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<UserRole>(e =>
        {
            e.ToTable("user_roles", "core");
            e.HasKey(x => new { x.UserId, x.RoleId });
            e.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<Notification>(e =>
        {
            e.ToTable("notifications", "core");
            e.HasIndex(x => new { x.UserId, x.ReadAt, x.CreatedAt });
            e.HasIndex(x => new { x.UserId, x.DedupKey }).IsUnique().HasFilter("dedup_key IS NOT NULL");
            e.Property(x => x.Title).HasMaxLength(300);
            e.Property(x => x.Link).HasMaxLength(500);
            e.Property(x => x.Module).HasMaxLength(50);
            e.Property(x => x.DedupKey).HasMaxLength(200);
        });
        mb.Entity<Attachment>(e =>
        {
            e.ToTable("attachments", "core");
            e.HasIndex(x => new { x.OwnerType, x.OwnerId });
            e.Property(x => x.OwnerType).HasMaxLength(50);
            e.Property(x => x.FileName).HasMaxLength(300);
            e.Property(x => x.ContentType).HasMaxLength(150);
            e.Property(x => x.StorageKey).HasMaxLength(500);
            e.Property(x => x.Category).HasMaxLength(30);
        });
        mb.Entity<AuditEntry>(e =>
        {
            e.ToTable("audit_log", "core");
            e.HasIndex(x => x.At);
            e.HasIndex(x => new { x.EntityType, x.EntityId });
            e.Property(x => x.Changes).HasColumnType("jsonb");
        });
        mb.Entity<UserPreference>(e =>
        {
            e.ToTable("user_preferences", "core");
            e.HasKey(x => new { x.UserId, x.Key });
            e.Property(x => x.Key).HasMaxLength(100);
            e.Property(x => x.Value).HasColumnType("jsonb");
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<DeviceToken>(e =>
        {
            e.ToTable("device_tokens", "core");
            e.HasKey(x => x.Token);
            e.HasIndex(x => x.UserId);
            e.Property(x => x.Token).HasMaxLength(512);
            e.Property(x => x.Platform).HasMaxLength(20);
            e.Property(x => x.Lang).HasMaxLength(5);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<SystemSetting>(e =>
        {
            e.ToTable("settings", "core");
            e.HasKey(x => x.Key);
        });

        // -------- Danh mục VPS --------
        mb.Entity<Department>(e =>
        {
            e.ToTable("departments", "catalog");
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(30);
            e.Property(x => x.Name).HasMaxLength(200);
            e.HasOne(x => x.Parent).WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
        });
        mb.Entity<Position>(e =>
        {
            e.ToTable("positions", "catalog");
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(30);
            e.Property(x => x.Name).HasMaxLength(150);
        });
        mb.Entity<CatalogItem>(e =>
        {
            e.ToTable("items", "catalog");
            e.HasIndex(x => new { x.Category, x.Code }).IsUnique();
            e.Property(x => x.Code).HasMaxLength(50);
            e.Property(x => x.Name).HasMaxLength(250);
        });
        mb.Entity<Partner>(e =>
        {
            e.ToTable("partners", "catalog");
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.TaxCode);
            e.Property(x => x.Code).HasMaxLength(30);
            e.Property(x => x.Name).HasMaxLength(300);
            e.Property(x => x.TaxCode).HasMaxLength(20);
        });
        mb.Entity<UserProject>(e =>
        {
            e.ToTable("user_projects", "core");
            e.HasKey(x => new { x.UserId, x.ProjectId });
            e.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<Project>(e =>
        {
            e.ToTable("projects", "core");
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(30);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.BankBin).HasMaxLength(10);
            e.Property(x => x.BankAccountNo).HasMaxLength(30);
        });
        mb.Entity<Building>(e =>
        {
            e.ToTable("buildings", "core");
            e.HasIndex(x => new { x.ProjectId, x.Code }).IsUnique();
            e.Property(x => x.Code).HasMaxLength(20);
            e.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        });
        mb.Entity<Apartment>(e =>
        {
            e.ToTable("apartments", "core");
            e.HasIndex(x => new { x.ProjectId, x.Code }).IsUnique();
            e.HasIndex(x => x.BuildingId);
            e.Property(x => x.Code).HasMaxLength(30);
            e.Property(x => x.Area).HasPrecision(10, 2);
            e.HasOne(x => x.Building).WithMany().HasForeignKey(x => x.BuildingId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
