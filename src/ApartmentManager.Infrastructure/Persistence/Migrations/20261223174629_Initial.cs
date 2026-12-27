using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ApartmentManager.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223174629_Initial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "amenity");

        migrationBuilder.EnsureSchema(
            name: "resident");

        migrationBuilder.EnsureSchema(
            name: "core");

        migrationBuilder.EnsureSchema(
            name: "ops");

        migrationBuilder.EnsureSchema(
            name: "billing");

        migrationBuilder.EnsureSchema(
            name: "catalog");

        migrationBuilder.EnsureSchema(
            name: "notice");

        migrationBuilder.EnsureSchema(
            name: "security");

        migrationBuilder.EnsureSchema(
            name: "helpdesk");

        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:PostgresExtension:btree_gist", ",,")
            .Annotation("Npgsql:PostgresExtension:unaccent", ",,");

        migrationBuilder.CreateTable(
            name: "attachments",
            schema: "core",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                owner_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                owner_id = table.Column<Guid>(type: "uuid", nullable: false),
                file_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                content_type = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                size = table.Column<long>(type: "bigint", nullable: false),
                storage_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_attachments", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "core",
            columns: table => new
            {
                id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: true),
                user_name = table.Column<string>(type: "text", nullable: true),
                action = table.Column<string>(type: "text", nullable: false),
                entity_type = table.Column<string>(type: "text", nullable: false),
                entity_id = table.Column<string>(type: "text", nullable: false),
                changes = table.Column<string>(type: "jsonb", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_audit_log", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "billing_periods",
            schema: "billing",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                period = table.Column<int>(type: "integer", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                generated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                issued_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                issued_by = table.Column<Guid>(type: "uuid", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_billing_periods", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "departments",
            schema: "catalog",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                head_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                phone = table.Column<string>(type: "text", nullable: true),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_departments", x => x.id);
                table.ForeignKey(
                    name: "fk_departments_departments_parent_id",
                    column: x => x.parent_id,
                    principalSchema: "catalog",
                    principalTable: "departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "items",
            schema: "catalog",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                category = table.Column<int>(type: "integer", nullable: false),
                code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                description = table.Column<string>(type: "text", nullable: true),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_items", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "notifications",
            schema: "core",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                message = table.Column<string>(type: "text", nullable: false),
                link = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                module = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                dedup_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                read_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notifications", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "partners",
            schema: "catalog",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                tax_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                address = table.Column<string>(type: "text", nullable: true),
                phone = table.Column<string>(type: "text", nullable: true),
                email = table.Column<string>(type: "text", nullable: true),
                representative = table.Column<string>(type: "text", nullable: true),
                bank_account = table.Column<string>(type: "text", nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_partners", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "positions",
            schema: "catalog",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                level = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_positions", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "projects",
            schema: "core",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                address = table.Column<string>(type: "text", nullable: true),
                investor = table.Column<string>(type: "text", nullable: true),
                hotline = table.Column<string>(type: "text", nullable: true),
                email = table.Column<string>(type: "text", nullable: true),
                bank_bin = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                bank_name = table.Column<string>(type: "text", nullable: true),
                bank_account_no = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                bank_account_name = table.Column<string>(type: "text", nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_projects", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "roles",
            schema: "core",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                description = table.Column<string>(type: "text", nullable: true),
                is_system = table.Column<bool>(type: "boolean", nullable: false),
                permissions = table.Column<List<string>>(type: "text[]", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_roles", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "settings",
            schema: "core",
            columns: table => new
            {
                key = table.Column<string>(type: "text", nullable: false),
                value = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_settings", x => x.key);
            });

        migrationBuilder.CreateTable(
            name: "users",
            schema: "core",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                last_project_id = table.Column<Guid>(type: "uuid", nullable: true),
                user_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                full_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                password_hash = table.Column<string>(type: "text", nullable: false),
                employee_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                department_id = table.Column<Guid>(type: "uuid", nullable: true),
                position_id = table.Column<Guid>(type: "uuid", nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                must_change_password = table.Column<bool>(type: "boolean", nullable: false),
                last_login_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                failed_login_count = table.Column<int>(type: "integer", nullable: false),
                locked_until = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                security_stamp = table.Column<int>(type: "integer", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_users", x => x.id);
                table.ForeignKey(
                    name: "fk_users_department_department_id",
                    column: x => x.department_id,
                    principalSchema: "catalog",
                    principalTable: "departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "fk_users_position_position_id",
                    column: x => x.position_id,
                    principalSchema: "catalog",
                    principalTable: "positions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "amenities",
            schema: "amenity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                description = table.Column<string>(type: "text", nullable: true),
                location = table.Column<string>(type: "text", nullable: true),
                open_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                close_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                slot_minutes = table.Column<int>(type: "integer", nullable: false),
                max_slots_per_booking = table.Column<int>(type: "integer", nullable: false),
                fee_per_slot = table.Column<decimal>(type: "numeric(14,0)", precision: 14, scale: 0, nullable: false),
                deposit = table.Column<decimal>(type: "numeric(14,0)", precision: 14, scale: 0, nullable: false),
                requires_approval = table.Column<bool>(type: "boolean", nullable: false),
                max_advance_days = table.Column<int>(type: "integer", nullable: false),
                max_active_per_apartment = table.Column<int>(type: "integer", nullable: false),
                rules = table.Column<string>(type: "text", nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_amenities", x => x.id);
                table.ForeignKey(
                    name: "fk_amenities_projects_project_id",
                    column: x => x.project_id,
                    principalSchema: "core",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "buildings",
            schema: "core",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                floors = table.Column<int>(type: "integer", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_buildings", x => x.id);
                table.ForeignKey(
                    name: "fk_buildings_projects_project_id",
                    column: x => x.project_id,
                    principalSchema: "core",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "fee_schedules",
            schema: "billing",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                rates = table.Column<string>(type: "jsonb", nullable: false),
                water_tiers_json = table.Column<string>(type: "jsonb", nullable: false),
                due_day = table.Column<int>(type: "integer", nullable: false),
                transfer_prefix = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                invoice_note = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_fee_schedules", x => x.id);
                table.ForeignKey(
                    name: "fk_fee_schedules_projects_project_id",
                    column: x => x.project_id,
                    principalSchema: "core",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "notices",
            schema: "notice",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                content = table.Column<string>(type: "text", nullable: false),
                category_id = table.Column<Guid>(type: "uuid", nullable: true),
                building_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                is_pinned = table.Column<bool>(type: "boolean", nullable: false),
                require_ack = table.Column<bool>(type: "boolean", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                published_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                expire_on = table.Column<DateOnly>(type: "date", nullable: true),
                push_sent = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notices", x => x.id);
                table.ForeignKey(
                    name: "fk_notices_items_category_id",
                    column: x => x.category_id,
                    principalSchema: "catalog",
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "fk_notices_projects_project_id",
                    column: x => x.project_id,
                    principalSchema: "core",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "residents",
            schema: "resident",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                full_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                email = table.Column<string>(type: "text", nullable: true),
                date_of_birth = table.Column<DateOnly>(type: "date", nullable: true),
                gender = table.Column<int>(type: "integer", nullable: false),
                id_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                nationality = table.Column<string>(type: "text", nullable: true),
                user_id = table.Column<Guid>(type: "uuid", nullable: true),
                note = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_residents", x => x.id);
                table.ForeignKey(
                    name: "fk_residents_projects_project_id",
                    column: x => x.project_id,
                    principalSchema: "core",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_residents_users_user_id",
                    column: x => x.user_id,
                    principalSchema: "core",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "user_projects",
            schema: "core",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_user_projects", x => new { x.user_id, x.project_id });
                table.ForeignKey(
                    name: "fk_user_projects_project_project_id",
                    column: x => x.project_id,
                    principalSchema: "core",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_user_projects_users_user_id",
                    column: x => x.user_id,
                    principalSchema: "core",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "user_roles",
            schema: "core",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                role_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_user_roles", x => new { x.user_id, x.role_id });
                table.ForeignKey(
                    name: "fk_user_roles_roles_role_id",
                    column: x => x.role_id,
                    principalSchema: "core",
                    principalTable: "roles",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_user_roles_users_user_id",
                    column: x => x.user_id,
                    principalSchema: "core",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "apartments",
            schema: "core",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                building_id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                floor = table.Column<int>(type: "integer", nullable: false),
                area = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                type = table.Column<int>(type: "integer", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                handover_date = table.Column<DateOnly>(type: "date", nullable: true),
                note = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_apartments", x => x.id);
                table.ForeignKey(
                    name: "fk_apartments_buildings_building_id",
                    column: x => x.building_id,
                    principalSchema: "core",
                    principalTable: "buildings",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_apartments_projects_project_id",
                    column: x => x.project_id,
                    principalSchema: "core",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "assets",
            schema: "ops",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                building_id = table.Column<Guid>(type: "uuid", nullable: true),
                code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                category_id = table.Column<Guid>(type: "uuid", nullable: true),
                location = table.Column<string>(type: "text", nullable: true),
                manufacturer = table.Column<string>(type: "text", nullable: true),
                model = table.Column<string>(type: "text", nullable: true),
                serial_no = table.Column<string>(type: "text", nullable: true),
                installed_on = table.Column<DateOnly>(type: "date", nullable: true),
                warranty_until = table.Column<DateOnly>(type: "date", nullable: true),
                vendor_id = table.Column<Guid>(type: "uuid", nullable: true),
                status = table.Column<int>(type: "integer", nullable: false),
                note = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_assets", x => x.id);
                table.ForeignKey(
                    name: "fk_assets_buildings_building_id",
                    column: x => x.building_id,
                    principalSchema: "core",
                    principalTable: "buildings",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "fk_assets_items_category_id",
                    column: x => x.category_id,
                    principalSchema: "catalog",
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "fk_assets_partners_vendor_id",
                    column: x => x.vendor_id,
                    principalSchema: "catalog",
                    principalTable: "partners",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "fk_assets_projects_project_id",
                    column: x => x.project_id,
                    principalSchema: "core",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "notice_reads",
            schema: "notice",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                notice_id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                read_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                acknowledged_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notice_reads", x => x.id);
                table.ForeignKey(
                    name: "fk_notice_reads_notices_notice_id",
                    column: x => x.notice_id,
                    principalSchema: "notice",
                    principalTable: "notices",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "apartment_members",
            schema: "resident",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                apartment_id = table.Column<Guid>(type: "uuid", nullable: false),
                resident_id = table.Column<Guid>(type: "uuid", nullable: false),
                role = table.Column<int>(type: "integer", nullable: false),
                is_householder = table.Column<bool>(type: "boolean", nullable: false),
                move_in_date = table.Column<DateOnly>(type: "date", nullable: true),
                move_out_date = table.Column<DateOnly>(type: "date", nullable: true),
                residence_registered = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_apartment_members", x => x.id);
                table.ForeignKey(
                    name: "fk_apartment_members_apartments_apartment_id",
                    column: x => x.apartment_id,
                    principalSchema: "core",
                    principalTable: "apartments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_apartment_members_residents_resident_id",
                    column: x => x.resident_id,
                    principalSchema: "resident",
                    principalTable: "residents",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "bookings",
            schema: "amenity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                amenity_id = table.Column<Guid>(type: "uuid", nullable: false),
                apartment_id = table.Column<Guid>(type: "uuid", nullable: false),
                booked_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                start_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                end_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                guests = table.Column<int>(type: "integer", nullable: false),
                fee = table.Column<decimal>(type: "numeric(14,0)", precision: 14, scale: 0, nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                note = table.Column<string>(type: "text", nullable: true),
                reject_reason = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_bookings", x => x.id);
                table.ForeignKey(
                    name: "fk_bookings_amenities_amenity_id",
                    column: x => x.amenity_id,
                    principalSchema: "amenity",
                    principalTable: "amenities",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_bookings_apartments_apartment_id",
                    column: x => x.apartment_id,
                    principalSchema: "core",
                    principalTable: "apartments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "invoices",
            schema: "billing",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                apartment_id = table.Column<Guid>(type: "uuid", nullable: false),
                period = table.Column<int>(type: "integer", nullable: false),
                code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                payment_ref = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                total = table.Column<decimal>(type: "numeric(14,0)", precision: 14, scale: 0, nullable: false),
                paid = table.Column<decimal>(type: "numeric(14,0)", precision: 14, scale: 0, nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                due_date = table.Column<DateOnly>(type: "date", nullable: false),
                is_published = table.Column<bool>(type: "boolean", nullable: false),
                cancel_reason = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_invoices", x => x.id);
                table.ForeignKey(
                    name: "fk_invoices_apartments_apartment_id",
                    column: x => x.apartment_id,
                    principalSchema: "core",
                    principalTable: "apartments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "meter_readings",
            schema: "billing",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                apartment_id = table.Column<Guid>(type: "uuid", nullable: false),
                period = table.Column<int>(type: "integer", nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                previous_index = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                current_index = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                meter_replaced = table.Column<bool>(type: "boolean", nullable: false),
                note = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_meter_readings", x => x.id);
                table.ForeignKey(
                    name: "fk_meter_readings_apartments_apartment_id",
                    column: x => x.apartment_id,
                    principalSchema: "core",
                    principalTable: "apartments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "parcels",
            schema: "security",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                apartment_id = table.Column<Guid>(type: "uuid", nullable: false),
                carrier = table.Column<string>(type: "text", nullable: true),
                tracking_no = table.Column<string>(type: "text", nullable: true),
                description = table.Column<string>(type: "text", nullable: true),
                recipient_name = table.Column<string>(type: "text", nullable: true),
                received_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                picked_up_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                picked_up_by = table.Column<string>(type: "text", nullable: true),
                shelf = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_parcels", x => x.id);
                table.ForeignKey(
                    name: "fk_parcels_apartments_apartment_id",
                    column: x => x.apartment_id,
                    principalSchema: "core",
                    principalTable: "apartments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "tickets",
            schema: "helpdesk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                apartment_id = table.Column<Guid>(type: "uuid", nullable: true),
                category_id = table.Column<Guid>(type: "uuid", nullable: true),
                title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                description = table.Column<string>(type: "text", nullable: false),
                location = table.Column<string>(type: "text", nullable: true),
                priority = table.Column<int>(type: "integer", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                channel = table.Column<int>(type: "integer", nullable: false),
                reporter_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                reporter_name = table.Column<string>(type: "text", nullable: true),
                reporter_phone = table.Column<string>(type: "text", nullable: true),
                assignee_id = table.Column<Guid>(type: "uuid", nullable: true),
                due_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                resolved_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                closed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                resolution = table.Column<string>(type: "text", nullable: true),
                rating = table.Column<int>(type: "integer", nullable: true),
                rating_comment = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_tickets", x => x.id);
                table.ForeignKey(
                    name: "fk_tickets_apartments_apartment_id",
                    column: x => x.apartment_id,
                    principalSchema: "core",
                    principalTable: "apartments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_tickets_items_category_id",
                    column: x => x.category_id,
                    principalSchema: "catalog",
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "fk_tickets_users_assignee_id",
                    column: x => x.assignee_id,
                    principalSchema: "core",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "vehicles",
            schema: "resident",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                apartment_id = table.Column<Guid>(type: "uuid", nullable: false),
                type = table.Column<int>(type: "integer", nullable: false),
                plate = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                brand = table.Column<string>(type: "text", nullable: true),
                color = table.Column<string>(type: "text", nullable: true),
                card_no = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                status = table.Column<int>(type: "integer", nullable: false),
                start_date = table.Column<DateOnly>(type: "date", nullable: false),
                end_date = table.Column<DateOnly>(type: "date", nullable: true),
                note = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_vehicles", x => x.id);
                table.ForeignKey(
                    name: "fk_vehicles_apartments_apartment_id",
                    column: x => x.apartment_id,
                    principalSchema: "core",
                    principalTable: "apartments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "visits",
            schema: "security",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                apartment_id = table.Column<Guid>(type: "uuid", nullable: false),
                visitor_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                phone = table.Column<string>(type: "text", nullable: true),
                id_last4 = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                group_size = table.Column<int>(type: "integer", nullable: false),
                vehicle_plate = table.Column<string>(type: "text", nullable: true),
                purpose_id = table.Column<Guid>(type: "uuid", nullable: true),
                note = table.Column<string>(type: "text", nullable: true),
                visit_date = table.Column<DateOnly>(type: "date", nullable: false),
                valid_until = table.Column<DateOnly>(type: "date", nullable: true),
                status = table.Column<int>(type: "integer", nullable: false),
                access_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                registered_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                is_walk_in = table.Column<bool>(type: "boolean", nullable: false),
                check_in_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                check_out_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                guard_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_visits", x => x.id);
                table.ForeignKey(
                    name: "fk_visits_apartments_apartment_id",
                    column: x => x.apartment_id,
                    principalSchema: "core",
                    principalTable: "apartments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_visits_items_purpose_id",
                    column: x => x.purpose_id,
                    principalSchema: "catalog",
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "maintenance_plans",
            schema: "ops",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "text", nullable: false),
                interval_days = table.Column<int>(type: "integer", nullable: false),
                next_due_on = table.Column<DateOnly>(type: "date", nullable: false),
                checklist = table.Column<string>(type: "text", nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_maintenance_plans", x => x.id);
                table.ForeignKey(
                    name: "fk_maintenance_plans_assets_asset_id",
                    column: x => x.asset_id,
                    principalSchema: "ops",
                    principalTable: "assets",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "invoice_lines",
            schema: "billing",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                fee_code = table.Column<string>(type: "text", nullable: false),
                description = table.Column<string>(type: "text", nullable: false),
                quantity = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                unit_price = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                amount = table.Column<decimal>(type: "numeric(14,0)", precision: 14, scale: 0, nullable: false),
                source_ref = table.Column<string>(type: "text", nullable: true),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_invoice_lines", x => x.id);
                table.ForeignKey(
                    name: "fk_invoice_lines_invoices_invoice_id",
                    column: x => x.invoice_id,
                    principalSchema: "billing",
                    principalTable: "invoices",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "payments",
            schema: "billing",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                amount = table.Column<decimal>(type: "numeric(14,0)", precision: 14, scale: 0, nullable: false),
                method = table.Column<int>(type: "integer", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                paid_date = table.Column<DateOnly>(type: "date", nullable: false),
                reference = table.Column<string>(type: "text", nullable: true),
                note = table.Column<string>(type: "text", nullable: true),
                reported_by = table.Column<Guid>(type: "uuid", nullable: true),
                confirmed_by = table.Column<Guid>(type: "uuid", nullable: true),
                confirmed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                reject_reason = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_payments", x => x.id);
                table.ForeignKey(
                    name: "fk_payments_invoices_invoice_id",
                    column: x => x.invoice_id,
                    principalSchema: "billing",
                    principalTable: "invoices",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ticket_comments",
            schema: "helpdesk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                ticket_id = table.Column<Guid>(type: "uuid", nullable: false),
                content = table.Column<string>(type: "text", nullable: false),
                is_internal = table.Column<bool>(type: "boolean", nullable: false),
                from_resident = table.Column<bool>(type: "boolean", nullable: false),
                system_event = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_ticket_comments", x => x.id);
                table.ForeignKey(
                    name: "fk_ticket_comments_tickets_ticket_id",
                    column: x => x.ticket_id,
                    principalSchema: "helpdesk",
                    principalTable: "tickets",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "maintenance_logs",
            schema: "ops",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                plan_id = table.Column<Guid>(type: "uuid", nullable: true),
                performed_on = table.Column<DateOnly>(type: "date", nullable: false),
                kind = table.Column<string>(type: "text", nullable: false),
                content = table.Column<string>(type: "text", nullable: false),
                performed_by = table.Column<string>(type: "text", nullable: true),
                cost = table.Column<decimal>(type: "numeric(14,0)", precision: 14, scale: 0, nullable: false),
                result = table.Column<string>(type: "text", nullable: true),
                ticket_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_maintenance_logs", x => x.id);
                table.ForeignKey(
                    name: "fk_maintenance_logs_assets_asset_id",
                    column: x => x.asset_id,
                    principalSchema: "ops",
                    principalTable: "assets",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_maintenance_logs_maintenance_plans_plan_id",
                    column: x => x.plan_id,
                    principalSchema: "ops",
                    principalTable: "maintenance_plans",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateIndex(
            name: "ix_amenities_project_id",
            schema: "amenity",
            table: "amenities",
            column: "project_id");

        migrationBuilder.CreateIndex(
            name: "ix_apartment_members_apartment_id_resident_id",
            schema: "resident",
            table: "apartment_members",
            columns: new[] { "apartment_id", "resident_id" });

        migrationBuilder.CreateIndex(
            name: "ix_apartment_members_resident_id",
            schema: "resident",
            table: "apartment_members",
            column: "resident_id");

        migrationBuilder.CreateIndex(
            name: "ix_apartments_building_id",
            schema: "core",
            table: "apartments",
            column: "building_id");

        migrationBuilder.CreateIndex(
            name: "ix_apartments_project_id_code",
            schema: "core",
            table: "apartments",
            columns: new[] { "project_id", "code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_assets_building_id",
            schema: "ops",
            table: "assets",
            column: "building_id");

        migrationBuilder.CreateIndex(
            name: "ix_assets_category_id",
            schema: "ops",
            table: "assets",
            column: "category_id");

        migrationBuilder.CreateIndex(
            name: "ix_assets_project_id_code",
            schema: "ops",
            table: "assets",
            columns: new[] { "project_id", "code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_assets_vendor_id",
            schema: "ops",
            table: "assets",
            column: "vendor_id");

        migrationBuilder.CreateIndex(
            name: "ix_attachments_owner_type_owner_id",
            schema: "core",
            table: "attachments",
            columns: new[] { "owner_type", "owner_id" });

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_at",
            schema: "core",
            table: "audit_log",
            column: "at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "core",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_billing_periods_project_id_period",
            schema: "billing",
            table: "billing_periods",
            columns: new[] { "project_id", "period" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_bookings_amenity_id_start_at",
            schema: "amenity",
            table: "bookings",
            columns: new[] { "amenity_id", "start_at" });

        migrationBuilder.CreateIndex(
            name: "ix_bookings_apartment_id",
            schema: "amenity",
            table: "bookings",
            column: "apartment_id");

        migrationBuilder.CreateIndex(
            name: "ix_bookings_project_id_status",
            schema: "amenity",
            table: "bookings",
            columns: new[] { "project_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_buildings_project_id_code",
            schema: "core",
            table: "buildings",
            columns: new[] { "project_id", "code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_departments_code",
            schema: "catalog",
            table: "departments",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_departments_parent_id",
            schema: "catalog",
            table: "departments",
            column: "parent_id");

        migrationBuilder.CreateIndex(
            name: "ix_fee_schedules_project_id",
            schema: "billing",
            table: "fee_schedules",
            column: "project_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_invoice_lines_invoice_id",
            schema: "billing",
            table: "invoice_lines",
            column: "invoice_id");

        migrationBuilder.CreateIndex(
            name: "ix_invoices_apartment_id_period",
            schema: "billing",
            table: "invoices",
            columns: new[] { "apartment_id", "period" });

        migrationBuilder.CreateIndex(
            name: "ix_invoices_code",
            schema: "billing",
            table: "invoices",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_invoices_payment_ref",
            schema: "billing",
            table: "invoices",
            column: "payment_ref",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_invoices_project_id_period_status",
            schema: "billing",
            table: "invoices",
            columns: new[] { "project_id", "period", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_items_category_code",
            schema: "catalog",
            table: "items",
            columns: new[] { "category", "code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_maintenance_logs_asset_id_performed_on",
            schema: "ops",
            table: "maintenance_logs",
            columns: new[] { "asset_id", "performed_on" });

        migrationBuilder.CreateIndex(
            name: "ix_maintenance_logs_plan_id",
            schema: "ops",
            table: "maintenance_logs",
            column: "plan_id");

        migrationBuilder.CreateIndex(
            name: "ix_maintenance_plans_asset_id",
            schema: "ops",
            table: "maintenance_plans",
            column: "asset_id");

        migrationBuilder.CreateIndex(
            name: "ix_maintenance_plans_next_due_on",
            schema: "ops",
            table: "maintenance_plans",
            column: "next_due_on");

        migrationBuilder.CreateIndex(
            name: "ix_meter_readings_apartment_id_kind_period",
            schema: "billing",
            table: "meter_readings",
            columns: new[] { "apartment_id", "kind", "period" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_meter_readings_project_id_period",
            schema: "billing",
            table: "meter_readings",
            columns: new[] { "project_id", "period" });

        migrationBuilder.CreateIndex(
            name: "ix_notice_reads_notice_id_user_id",
            schema: "notice",
            table: "notice_reads",
            columns: new[] { "notice_id", "user_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_notices_category_id",
            schema: "notice",
            table: "notices",
            column: "category_id");

        migrationBuilder.CreateIndex(
            name: "ix_notices_project_id_status_published_at",
            schema: "notice",
            table: "notices",
            columns: new[] { "project_id", "status", "published_at" });

        migrationBuilder.CreateIndex(
            name: "ix_notifications_user_id_dedup_key",
            schema: "core",
            table: "notifications",
            columns: new[] { "user_id", "dedup_key" },
            unique: true,
            filter: "dedup_key IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_notifications_user_id_read_at_created_at",
            schema: "core",
            table: "notifications",
            columns: new[] { "user_id", "read_at", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_parcels_apartment_id_status",
            schema: "security",
            table: "parcels",
            columns: new[] { "apartment_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_parcels_project_id_status",
            schema: "security",
            table: "parcels",
            columns: new[] { "project_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_partners_code",
            schema: "catalog",
            table: "partners",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_partners_tax_code",
            schema: "catalog",
            table: "partners",
            column: "tax_code");

        migrationBuilder.CreateIndex(
            name: "ix_payments_invoice_id",
            schema: "billing",
            table: "payments",
            column: "invoice_id");

        migrationBuilder.CreateIndex(
            name: "ix_payments_project_id_status",
            schema: "billing",
            table: "payments",
            columns: new[] { "project_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_positions_code",
            schema: "catalog",
            table: "positions",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_projects_code",
            schema: "core",
            table: "projects",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_residents_project_id_phone",
            schema: "resident",
            table: "residents",
            columns: new[] { "project_id", "phone" });

        migrationBuilder.CreateIndex(
            name: "ix_residents_user_id",
            schema: "resident",
            table: "residents",
            column: "user_id",
            unique: true,
            filter: "user_id IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_roles_code",
            schema: "core",
            table: "roles",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_ticket_comments_ticket_id",
            schema: "helpdesk",
            table: "ticket_comments",
            column: "ticket_id");

        migrationBuilder.CreateIndex(
            name: "ix_tickets_apartment_id",
            schema: "helpdesk",
            table: "tickets",
            column: "apartment_id");

        migrationBuilder.CreateIndex(
            name: "ix_tickets_assignee_id",
            schema: "helpdesk",
            table: "tickets",
            column: "assignee_id");

        migrationBuilder.CreateIndex(
            name: "ix_tickets_category_id",
            schema: "helpdesk",
            table: "tickets",
            column: "category_id");

        migrationBuilder.CreateIndex(
            name: "ix_tickets_code",
            schema: "helpdesk",
            table: "tickets",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_tickets_project_id_status",
            schema: "helpdesk",
            table: "tickets",
            columns: new[] { "project_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_user_projects_project_id",
            schema: "core",
            table: "user_projects",
            column: "project_id");

        migrationBuilder.CreateIndex(
            name: "ix_user_roles_role_id",
            schema: "core",
            table: "user_roles",
            column: "role_id");

        migrationBuilder.CreateIndex(
            name: "ix_users_department_id",
            schema: "core",
            table: "users",
            column: "department_id");

        migrationBuilder.CreateIndex(
            name: "ix_users_email",
            schema: "core",
            table: "users",
            column: "email");

        migrationBuilder.CreateIndex(
            name: "ix_users_position_id",
            schema: "core",
            table: "users",
            column: "position_id");

        migrationBuilder.CreateIndex(
            name: "ix_users_user_name",
            schema: "core",
            table: "users",
            column: "user_name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_vehicles_apartment_id",
            schema: "resident",
            table: "vehicles",
            column: "apartment_id");

        migrationBuilder.CreateIndex(
            name: "ix_vehicles_project_id_card_no",
            schema: "resident",
            table: "vehicles",
            columns: new[] { "project_id", "card_no" },
            unique: true,
            filter: "card_no IS NOT NULL AND status = 0");

        migrationBuilder.CreateIndex(
            name: "ix_vehicles_project_id_plate",
            schema: "resident",
            table: "vehicles",
            columns: new[] { "project_id", "plate" });

        migrationBuilder.CreateIndex(
            name: "ix_visits_apartment_id",
            schema: "security",
            table: "visits",
            column: "apartment_id");

        migrationBuilder.CreateIndex(
            name: "ix_visits_project_id_access_code",
            schema: "security",
            table: "visits",
            columns: new[] { "project_id", "access_code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_visits_project_id_visit_date_status",
            schema: "security",
            table: "visits",
            columns: new[] { "project_id", "visit_date", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_visits_purpose_id",
            schema: "security",
            table: "visits",
            column: "purpose_id");

        // Chống đặt trùng khung giờ tiện ích ở mức database
        migrationBuilder.Sql(ApartmentManager.Modules.Amenities.AmenitiesModel.ExclusionSql);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "apartment_members",
            schema: "resident");

        migrationBuilder.DropTable(
            name: "attachments",
            schema: "core");

        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "core");

        migrationBuilder.DropTable(
            name: "billing_periods",
            schema: "billing");

        migrationBuilder.DropTable(
            name: "bookings",
            schema: "amenity");

        migrationBuilder.DropTable(
            name: "fee_schedules",
            schema: "billing");

        migrationBuilder.DropTable(
            name: "invoice_lines",
            schema: "billing");

        migrationBuilder.DropTable(
            name: "maintenance_logs",
            schema: "ops");

        migrationBuilder.DropTable(
            name: "meter_readings",
            schema: "billing");

        migrationBuilder.DropTable(
            name: "notice_reads",
            schema: "notice");

        migrationBuilder.DropTable(
            name: "notifications",
            schema: "core");

        migrationBuilder.DropTable(
            name: "parcels",
            schema: "security");

        migrationBuilder.DropTable(
            name: "payments",
            schema: "billing");

        migrationBuilder.DropTable(
            name: "settings",
            schema: "core");

        migrationBuilder.DropTable(
            name: "ticket_comments",
            schema: "helpdesk");

        migrationBuilder.DropTable(
            name: "user_projects",
            schema: "core");

        migrationBuilder.DropTable(
            name: "user_roles",
            schema: "core");

        migrationBuilder.DropTable(
            name: "vehicles",
            schema: "resident");

        migrationBuilder.DropTable(
            name: "visits",
            schema: "security");

        migrationBuilder.DropTable(
            name: "residents",
            schema: "resident");

        migrationBuilder.DropTable(
            name: "amenities",
            schema: "amenity");

        migrationBuilder.DropTable(
            name: "maintenance_plans",
            schema: "ops");

        migrationBuilder.DropTable(
            name: "notices",
            schema: "notice");

        migrationBuilder.DropTable(
            name: "invoices",
            schema: "billing");

        migrationBuilder.DropTable(
            name: "tickets",
            schema: "helpdesk");

        migrationBuilder.DropTable(
            name: "roles",
            schema: "core");

        migrationBuilder.DropTable(
            name: "assets",
            schema: "ops");

        migrationBuilder.DropTable(
            name: "apartments",
            schema: "core");

        migrationBuilder.DropTable(
            name: "users",
            schema: "core");

        migrationBuilder.DropTable(
            name: "items",
            schema: "catalog");

        migrationBuilder.DropTable(
            name: "partners",
            schema: "catalog");

        migrationBuilder.DropTable(
            name: "buildings",
            schema: "core");

        migrationBuilder.DropTable(
            name: "departments",
            schema: "catalog");

        migrationBuilder.DropTable(
            name: "positions",
            schema: "catalog");

        migrationBuilder.DropTable(
            name: "projects",
            schema: "core");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:PostgresExtension:btree_gist", ",,")
            .OldAnnotation("Npgsql:PostgresExtension:unaccent", ",,");
    }
}
