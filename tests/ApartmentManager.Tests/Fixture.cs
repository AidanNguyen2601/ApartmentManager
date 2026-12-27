using ApartmentManager.Infrastructure;
using ApartmentManager.Infrastructure.Persistence;
using ApartmentManager.Modules.Core.Application;
using ApartmentManager.Modules.Core.Domain;
using ApartmentManager.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace ApartmentManager.Tests;

/// <summary>Người dùng giả lập, đổi được trong test.</summary>
public sealed class TestUser : ICurrentUser
{
    public Guid? UserId { get; set; }
    public string? UserName { get; set; }
    public string? FullName { get; set; }
    public Guid? DepartmentId { get; set; }
    public bool IsAuthenticated => UserId != null;
    public HashSet<string> Perms { get; set; } = [];
    public IReadOnlySet<string> Permissions => Perms;
    public bool HasPermission(string permission) => Perms.Contains(permission);
    public Guid? ProjectId { get; set; }
    public bool IsResident { get; set; }
    public HashSet<Guid> Projects { get; set; } = [];
    public IReadOnlyList<Guid>? BuildingScope { get; set; }
    public bool CanAccessProject(Guid projectId) => !IsResident && Projects.Contains(projectId);
}

/// <summary>Tạo database PostgreSQL riêng cho mỗi lần chạy test (dữ liệu mẫu đầy đủ), xoá khi xong.</summary>
public sealed class DbFixture : IAsyncLifetime
{
    private readonly string _server = Environment.GetEnvironmentVariable("APARTMENT_TEST_DB") ?? "Host=localhost;Port=5432;Username=postgres;Password=postgres";
    private string _dbName = "";
    public ServiceProvider Services { get; private set; } = default!;
    public TestUser User { get; } = new();
    public bool Available { get; private set; }

    public async ValueTask InitializeAsync()
    {
        _dbName = $"qlcc_test_{Guid.NewGuid():N}"[..24];
        try
        {
            await using var conn = new NpgsqlConnection(_server + ";Database=postgres;Timeout=3");
            await conn.OpenAsync();
            Available = true;
        }
        catch { return; }

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Main"] = $"{_server};Database={_dbName}",
            ["Storage:RootPath"] = Path.Combine(Path.GetTempPath(), _dbName),
            ["Seed:Demo"] = "true",
        }).Build();
        var s = new ServiceCollection();
        s.AddLogging();
        s.AddSingleton<ICurrentUser>(User);
        s.AddApartmentManager(config, runJobs: false);
        Services = s.BuildServiceProvider();
        await Services.GetRequiredService<DataSeeder>().RunAsync();
    }

    public T Get<T>() where T : notnull => Services.CreateScope().ServiceProvider.GetRequiredService<T>();

    /// <summary>Đăng nhập giả lập: nhân viên (chọn dự án theo mã) hoặc cư dân (tên đăng nhập = SĐT).</summary>
    public async Task<Guid> As(string userName, string? projectCode = "SRR")
    {
        await using var db = Get<IAppDbFactory>().Create();
        var id = await db.Set<AppUser>().Where(u => u.UserName == userName).Select(u => u.Id).SingleAsync();
        var s = (await Get<AuthService>().GetSessionAsync(id))!;
        User.UserId = s.Id; User.UserName = s.UserName; User.FullName = s.FullName; User.DepartmentId = s.DepartmentId; User.Perms = s.Permissions.ToHashSet();
        User.IsResident = s.Kind == UserKind.Resident;
        User.Projects = s.ProjectIds.ToHashSet();
        User.ProjectId = User.IsResident || projectCode is null ? null : await db.Set<Project>().Where(p => p.Code == projectCode).Select(p => p.Id).SingleAsync();
        User.BuildingScope = User.ProjectId is { } pid ? s.BuildingScope(pid) : null;
        return id;
    }

    public async Task<Guid> ProjectIdAsync(string code)
    {
        await using var db = Get<IAppDbFactory>().Create();
        return await db.Set<Project>().Where(p => p.Code == code).Select(p => p.Id).SingleAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (!Available) return;
        await Services.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        await using var conn = new NpgsqlConnection(_server + ";Database=postgres");
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand($"DROP DATABASE IF EXISTS {_dbName} WITH (FORCE)", conn);
        await cmd.ExecuteNonQueryAsync();
        // tài khoản báo cáo riêng của database thử nghiệm
        await using var drop = new NpgsqlCommand($"DROP ROLE IF EXISTS rpt_{_dbName}", conn);
        await drop.ExecuteNonQueryAsync();
    }
}

[CollectionDefinition("db")]
public sealed class DbCollection : ICollectionFixture<DbFixture>;
