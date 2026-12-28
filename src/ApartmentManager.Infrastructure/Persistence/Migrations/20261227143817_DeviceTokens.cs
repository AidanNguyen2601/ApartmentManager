using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApartmentManager.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261227143817_DeviceTokens : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "device_tokens",
            schema: "core",
            columns: table => new
            {
                token = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                platform = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                lang = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                last_seen_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_device_tokens", x => x.token);
                table.ForeignKey(
                    name: "fk_device_tokens_users_user_id",
                    column: x => x.user_id,
                    principalSchema: "core",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_device_tokens_user_id",
            schema: "core",
            table: "device_tokens",
            column: "user_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "device_tokens",
            schema: "core");
    }
}
