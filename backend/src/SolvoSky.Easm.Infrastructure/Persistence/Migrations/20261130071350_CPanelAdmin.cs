using System;
using System.Collections.Generic;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CPanelAdmin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_organizations_name",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.EnsureSchema(
                name: "audit");

            migrationBuilder.EnsureSchema(
                name: "scope");

            migrationBuilder.EnsureSchema(
                name: "scanning");

            migrationBuilder.EnsureSchema(
                name: "operations");

            migrationBuilder.CreateSequence(
                name: "organization_reference_seq",
                schema: "tenancy");

            migrationBuilder.CreateSequence(
                name: "takedown_reference_seq",
                schema: "operations");

            migrationBuilder.CreateSequence(
                name: "user_reference_seq",
                schema: "identity");

            migrationBuilder.AddColumn<string>(
                name: "reference",
                schema: "identity",
                table: "users",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "amount",
                schema: "tenancy",
                table: "organizations",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "analyst_allowance",
                schema: "tenancy",
                table: "organizations",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "deleted_at",
                schema: "tenancy",
                table: "organizations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ends_on",
                schema: "tenancy",
                table: "organizations",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<int>(
                name: "identifier_allowance",
                schema: "tenancy",
                table: "organizations",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "is_deleted",
                schema: "tenancy",
                table: "organizations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<List<string>>(
                name: "modules",
                schema: "tenancy",
                table: "organizations",
                type: "text[]",
                nullable: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "onboarded_on",
                schema: "tenancy",
                table: "organizations",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<int>(
                name: "org_admin_allowance",
                schema: "tenancy",
                table: "organizations",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "plan",
                schema: "tenancy",
                table: "organizations",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "reference",
                schema: "tenancy",
                table: "organizations",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "scanning_enabled",
                schema: "tenancy",
                table: "organizations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "starts_on",
                schema: "tenancy",
                table: "organizations",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<string>(
                name: "status_before_pause",
                schema: "tenancy",
                table: "organizations",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "subscription_status",
                schema: "tenancy",
                table: "organizations",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "term",
                schema: "tenancy",
                table: "organizations",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "entries",
                schema: "audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: true),
                    action = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    target_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    target_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_entries", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "identifiers",
                schema: "scope",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    value = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reviewed_by = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    review_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    last_scanned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_identifiers", x => x.id);
                    table.ForeignKey(
                        name: "fk_identifiers_organizations_organization_id",
                        column: x => x.organization_id,
                        principalSchema: "tenancy",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "module_scan_settings",
                schema: "scanning",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    module_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    last_requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_requested_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_module_scan_settings", x => x.id);
                    table.ForeignKey(
                        name: "fk_module_scan_settings_organizations_organization_id",
                        column: x => x.organization_id,
                        principalSchema: "tenancy",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "subscription_events",
                schema: "tenancy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    action = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    plan = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    modules = table.Column<List<string>>(type: "text[]", nullable: false),
                    term = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    starts_on = table.Column<DateOnly>(type: "date", nullable: false),
                    ends_on = table.Column<DateOnly>(type: "date", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    org_admin_allowance = table.Column<int>(type: "integer", nullable: false),
                    analyst_allowance = table.Column<int>(type: "integer", nullable: false),
                    identifier_allowance = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_subscription_events", x => x.id);
                    table.ForeignKey(
                        name: "fk_subscription_events_organizations_organization_id",
                        column: x => x.organization_id,
                        principalSchema: "tenancy",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "takedowns",
                schema: "operations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reference = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    vector = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    target_url = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    priority = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    filed_on = table.Column<DateOnly>(type: "date", nullable: false),
                    due_on = table.Column<DateOnly>(type: "date", nullable: false),
                    latest_note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_takedowns", x => x.id);
                    table.CheckConstraint("ck_takedowns_dates", "due_on >= filed_on");
                    table.ForeignKey(
                        name: "fk_takedowns_organizations_organization_id",
                        column: x => x.organization_id,
                        principalSchema: "tenancy",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ux_users_reference",
                schema: "identity",
                table: "users",
                column: "reference",
                unique: true,
                filter: "reference IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_organizations_ends_on",
                schema: "tenancy",
                table: "organizations",
                column: "ends_on");

            migrationBuilder.CreateIndex(
                name: "ux_organizations_name",
                schema: "tenancy",
                table: "organizations",
                column: "name",
                unique: true,
                filter: "is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ux_organizations_reference",
                schema: "tenancy",
                table: "organizations",
                column: "reference",
                unique: true,
                filter: "reference IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_organizations_allowances",
                schema: "tenancy",
                table: "organizations",
                sql: "org_admin_allowance >= 0 AND analyst_allowance >= 0 AND identifier_allowance >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_organizations_amount",
                schema: "tenancy",
                table: "organizations",
                sql: "amount >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_organizations_period",
                schema: "tenancy",
                table: "organizations",
                sql: "ends_on >= starts_on");

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_occurred",
                schema: "audit",
                table: "entries",
                column: "occurred_at");

            migrationBuilder.CreateIndex(
                name: "ix_audit_entries_organization_occurred",
                schema: "audit",
                table: "entries",
                columns: new[] { "organization_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "ix_identifiers_organization_status",
                schema: "scope",
                table: "identifiers",
                columns: new[] { "organization_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_identifiers_status_created",
                schema: "scope",
                table: "identifiers",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ux_identifiers_organization_type_value",
                schema: "scope",
                table: "identifiers",
                columns: new[] { "organization_id", "type_code", "value" },
                unique: true,
                filter: "is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ux_module_scan_settings_organization_module",
                schema: "scanning",
                table: "module_scan_settings",
                columns: new[] { "organization_id", "module_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_subscription_events_organization_occurred",
                schema: "tenancy",
                table: "subscription_events",
                columns: new[] { "organization_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "ix_takedowns_filed_on",
                schema: "operations",
                table: "takedowns",
                column: "filed_on");

            migrationBuilder.CreateIndex(
                name: "ix_takedowns_organization_status",
                schema: "operations",
                table: "takedowns",
                columns: new[] { "organization_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ux_takedowns_reference",
                schema: "operations",
                table: "takedowns",
                column: "reference",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "entries",
                schema: "audit");

            migrationBuilder.DropTable(
                name: "identifiers",
                schema: "scope");

            migrationBuilder.DropTable(
                name: "module_scan_settings",
                schema: "scanning");

            migrationBuilder.DropTable(
                name: "subscription_events",
                schema: "tenancy");

            migrationBuilder.DropTable(
                name: "takedowns",
                schema: "operations");

            migrationBuilder.DropIndex(
                name: "ux_users_reference",
                schema: "identity",
                table: "users");

            migrationBuilder.DropIndex(
                name: "ix_organizations_ends_on",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropIndex(
                name: "ux_organizations_name",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropIndex(
                name: "ux_organizations_reference",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_organizations_allowances",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_organizations_amount",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_organizations_period",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "reference",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "amount",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "analyst_allowance",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "ends_on",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "identifier_allowance",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "is_deleted",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "modules",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "onboarded_on",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "org_admin_allowance",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "plan",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "reference",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "scanning_enabled",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "starts_on",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "status_before_pause",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "subscription_status",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "term",
                schema: "tenancy",
                table: "organizations");

            migrationBuilder.DropSequence(
                name: "organization_reference_seq",
                schema: "tenancy");

            migrationBuilder.DropSequence(
                name: "takedown_reference_seq",
                schema: "operations");

            migrationBuilder.DropSequence(
                name: "user_reference_seq",
                schema: "identity");

            migrationBuilder.CreateIndex(
                name: "ux_organizations_name",
                schema: "tenancy",
                table: "organizations",
                column: "name",
                unique: true);
        }
    }
}