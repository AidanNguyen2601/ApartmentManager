using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace ApartmentManager.Infrastructure.Persistence;

public sealed partial class DataSeeder
{
    /// <summary>
    /// Tài khoản PostgreSQL riêng cho báo cáo: chỉ đăng nhập và đọc các view schema <c>report</c>.
    /// Mật khẩu ngẫu nhiên, đổi mỗi lần ứng dụng khởi động (không cần cấu hình, không lưu ở đâu).
    /// Tài khoản ứng dụng cần quyền CREATEROLE; không có thì chức năng báo cáo tắt và ghi cảnh báo.
    /// </summary>
    private async Task EnsureReportAccountAsync(AppDbContext db, CancellationToken ct)
    {
        var cs = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString());
        var database = cs.Database ?? "postgres";
        // Mỗi database một tài khoản (máy chủ dùng chung cho nhiều database / bản thử nghiệm)
        var role = ("rpt_" + new string(database.ToLowerInvariant().Where(c => char.IsAsciiLetterOrDigit(c) || c == '_').ToArray()));
        if (role.Length > 60) role = role[..60];
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        try
        {
            // DDL không dùng tham số được: tên tài khoản chỉ gồm a-z0-9_, mật khẩu là chuỗi hex, tên database đã thoát dấu "
            var dbName = database.Replace("\"", "\"\"");
            var sql = $"""
                DO $$ BEGIN
                    IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = '{role}') THEN
                        CREATE ROLE "{role}" LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT;
                    END IF;
                END $$;
                ALTER ROLE "{role}" WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT NOREPLICATION NOBYPASSRLS CONNECTION LIMIT 30 PASSWORD '{password}';
                GRANT CONNECT, TEMPORARY ON DATABASE "{dbName}" TO "{role}";
                GRANT USAGE ON SCHEMA report TO "{role}";
                GRANT SELECT ON ALL TABLES IN SCHEMA report TO "{role}";
                GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA report TO "{role}";
                REVOKE CREATE ON SCHEMA public FROM "{role}";
                """;
            await db.Database.ExecuteSqlRawAsync(sql, ct);
            cs.Username = role;
            cs.Password = password;
            cs.Pooling = true;
            cs.MaxPoolSize = 20;
            cs.ApplicationName = "qlcc-report";
            reportDb.Configure(cs.ConnectionString);
        }
        catch (PostgresException ex)
        {
            reportDb.Disable("tài khoản cơ sở dữ liệu của ứng dụng không có quyền tạo tài khoản báo cáo (CREATEROLE).");
            log.LogWarning(ex, "Không thiết lập được tài khoản báo cáo chỉ đọc; tắt chức năng báo cáo.");
        }
    }
}
