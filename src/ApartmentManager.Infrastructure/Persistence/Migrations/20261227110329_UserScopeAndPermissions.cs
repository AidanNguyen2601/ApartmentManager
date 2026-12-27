using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApartmentManager.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261227110329_UserScopeAndPermissions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<List<string>>(
            name: "denied_permissions",
            schema: "core",
            table: "users",
            type: "text[]",
            nullable: false,
            defaultValueSql: "'{}'");

        migrationBuilder.AddColumn<List<string>>(
            name: "extra_permissions",
            schema: "core",
            table: "users",
            type: "text[]",
            nullable: false,
            defaultValueSql: "'{}'");

        migrationBuilder.CreateTable(
            name: "user_buildings",
            schema: "core",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                building_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_user_buildings", x => new { x.user_id, x.building_id });
                table.ForeignKey(
                    name: "fk_user_buildings_building_building_id",
                    column: x => x.building_id,
                    principalSchema: "core",
                    principalTable: "buildings",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_user_buildings_users_user_id",
                    column: x => x.user_id,
                    principalSchema: "core",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_user_buildings_building_id",
            schema: "core",
            table: "user_buildings",
            column: "building_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "user_buildings",
            schema: "core");

        migrationBuilder.DropColumn(
            name: "denied_permissions",
            schema: "core",
            table: "users");

        migrationBuilder.DropColumn(
            name: "extra_permissions",
            schema: "core",
            table: "users");
    }
}
