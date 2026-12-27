using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApartmentManager.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261227114109_Reporting : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Schema report: hàm ngữ cảnh + view dữ liệu cho báo cáo (chỉ đọc, lọc theo dự án / toà)
        migrationBuilder.Sql(ApartmentManager.Modules.Reports.ReportViewsSql.FunctionsV1);
        migrationBuilder.Sql(ApartmentManager.Modules.Reports.ReportViewsSql.ViewsV1);
        migrationBuilder.EnsureSchema(
            name: "reports");

        migrationBuilder.CreateTable(
            name: "definitions",
            schema: "reports",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                description = table.Column<string>(type: "text", nullable: true),
                group = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                sql = table.Column<string>(type: "text", nullable: false),
                required_permission = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                chart = table.Column<int>(type: "integer", nullable: false),
                chart_values = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_definitions", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_definitions_code",
            schema: "reports",
            table: "definitions",
            column: "code",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(ApartmentManager.Modules.Reports.ReportViewsSql.Drop);
        migrationBuilder.DropTable(
            name: "definitions",
            schema: "reports");
    }
}
