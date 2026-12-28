using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using ApartmentManager.Infrastructure.Persistence;
using ApartmentManager.Modules.Amenities;
using ApartmentManager.Modules.Billing;
using ApartmentManager.Modules.Core;
using ApartmentManager.Modules.Helpdesk;
using ApartmentManager.Modules.Notices;
using ApartmentManager.Modules.Operations;
using ApartmentManager.Modules.Residents;
using ApartmentManager.Modules.Security;
using ApartmentManager.SharedKernel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ApartmentManager.Infrastructure;

public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
    public DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
}

/// <summary>PBKDF2-SHA256, 210.000 vòng (khuyến nghị OWASP), salt 16 byte. Định dạng: v1.{iter}.{salt}.{hash}</summary>
public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const int Iterations = 210_000;

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
        return $"v1.{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public bool Verify(string stored, string password)
    {
        var parts = stored.Split('.');
        if (parts.Length != 4 || parts[0] != "v1" || !int.TryParse(parts[1], out var iter)) return false;
        var salt = Convert.FromBase64String(parts[2]);
        var expected = Convert.FromBase64String(parts[3]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iter, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}

public sealed class StorageOptions
{
    public string RootPath { get; set; } = "data/files";
}

/// <summary>Lưu file trên đĩa: {root}/{folder}/{guid}{ext}. Chống truy cập ngoài thư mục gốc.</summary>
public sealed class LocalFileStorage(IOptions<StorageOptions> opt) : IFileStorage
{
    private readonly string _root = Path.GetFullPath(opt.Value.RootPath);

    private string PathOf(string key)
    {
        var full = Path.GetFullPath(Path.Combine(_root, key));
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal)) throw new UnauthorizedAccessException("Đường dẫn file không hợp lệ.");
        return full;
    }

    public async Task<string> SaveAsync(Stream content, string folder, string fileName, CancellationToken ct = default)
    {
        var safeFolder = string.Join('/', folder.Split('/', '\\').Where(s => s is not ("" or "." or "..")));
        var key = $"{safeFolder}/{Guid.CreateVersion7():N}{Path.GetExtension(fileName).ToLowerInvariant()}";
        var path = PathOf(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var fs = File.Create(path);
        await content.CopyToAsync(fs, ct);
        return key;
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken ct = default)
    {
        var path = PathOf(key);
        return Task.FromResult<Stream?>(File.Exists(path) ? File.OpenRead(path) : null);
    }

    public Task DeleteAsync(string key, CancellationToken ct = default)
    {
        var path = PathOf(key);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }
}

public sealed class SmtpOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string? User { get; set; }
    public string? Password { get; set; }
    public string? From { get; set; }
    public string FromName { get; set; } = "Ban quản lý chung cư";
}

public sealed class SmtpEmailSender(IOptions<SmtpOptions> opt) : IEmailSender
{
    private readonly SmtpOptions _o = opt.Value;
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_o.Host) && !string.IsNullOrWhiteSpace(_o.From);

    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        if (!IsConfigured) return;
        using var client = new SmtpClient(_o.Host, _o.Port) { EnableSsl = _o.EnableSsl };
        if (!string.IsNullOrEmpty(_o.User)) client.Credentials = new NetworkCredential(_o.User, _o.Password);
        using var msg = new MailMessage { From = new MailAddress(_o.From!, _o.FromName), Subject = subject, Body = htmlBody, IsBodyHtml = true };
        msg.To.Add(to);
        await client.SendMailAsync(msg, ct);
    }
}

/// <summary>Chạy các IScheduledJob theo chu kỳ của từng job. Lỗi một job không ảnh hưởng job khác.</summary>
public sealed class JobRunner(IServiceScopeFactory scopes, ILogger<JobRunner> log) : BackgroundService
{
    private readonly Dictionary<string, DateTime> _lastRun = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            using var scope = scopes.CreateScope();
            foreach (var job in scope.ServiceProvider.GetServices<IScheduledJob>())
            {
                var key = job.GetType().FullName!;
                if (_lastRun.TryGetValue(key, out var last) && DateTime.UtcNow - last < job.Interval) continue;
                _lastRun[key] = DateTime.UtcNow;
                try { await job.RunAsync(stoppingToken); }
                catch (Exception ex) when (ex is not OperationCanceledException) { log.LogError(ex, "Job {Job} lỗi", job.Name); }
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

/// <summary>Lấy các lượt thông báo đẩy trong hàng đợi và gửi lần lượt (Firebase). Lỗi một lượt không chặn các lượt sau.</summary>
public sealed class PushDispatcher(ApartmentManager.Modules.Core.Application.PushQueue queue, IServiceScopeFactory scopes, ILogger<PushDispatcher> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<ApartmentManager.Modules.Core.Application.PushDelivery>().DeliverAsync(job, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { log.LogWarning(ex, "Gửi thông báo đẩy lỗi"); }
        }
    }
}

public static class InfrastructureSetup
{
    /// <summary>Đăng ký hạ tầng + toàn bộ phân hệ. ICurrentUser do tầng Web cung cấp.</summary>
    public static IServiceCollection AddApartmentManager(this IServiceCollection s, IConfiguration config, bool runJobs = true)
    {
        var cs = config.GetConnectionString("Main") ?? throw new InvalidOperationException("Thiếu ConnectionStrings:Main");
        s.AddSingleton(DbOptions.Build(cs));
        s.AddScoped<IAppDbFactory, AppDbFactory>();
        s.AddSingleton<IClock, SystemClock>();
        s.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        s.Configure<StorageOptions>(config.GetSection("Storage"));
        s.AddSingleton<IFileStorage, LocalFileStorage>();
        s.Configure<SmtpOptions>(config.GetSection("Smtp"));
        s.AddSingleton<IEmailSender, SmtpEmailSender>();
        s.Configure<SeedOptions>(config.GetSection("Seed"));
        s.AddScoped<DataSeeder>();

        s.AddCoreModule().AddResidentsModule().AddBillingModule().AddHelpdeskModule()
         .AddAmenitiesModule().AddNoticesModule().AddSecurityModule().AddOperationsModule();
        ApartmentManager.Modules.Reports.ReportsModuleRegistration.AddReportsModule(s);

        if (runJobs) s.AddHostedService<JobRunner>();
        s.AddHostedService<PushDispatcher>();
        return s;
    }
}
