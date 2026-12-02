using System;
using System.Collections.Generic;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AssetScopeScanning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "results");

            migrationBuilder.CreateSequence(
                name: "finding_reference_seq",
                schema: "results");

            migrationBuilder.CreateTable(
                name: "assets",
                schema: "results",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    value = table.Column<string>(type: "character varying(253)", maxLength: 253, nullable: false),
                    root_domain = table.Column<string>(type: "character varying(253)", maxLength: 253, nullable: false),
                    identifier_id = table.Column<Guid>(type: "uuid", nullable: true),
                    state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    first_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_checked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    new_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    missed_scans = table.Column<int>(type: "integer", nullable: false),
                    sources = table.Column<List<string>>(type: "text[]", nullable: false),
                    addresses = table.Column<List<string>>(type: "text[]", nullable: false),
                    cname_chain = table.Column<List<string>>(type: "text[]", nullable: false),
                    is_wildcard = table.Column<bool>(type: "boolean", nullable: false),
                    dangling_cname = table.Column<bool>(type: "boolean", nullable: false),
                    has_non_public_address = table.Column<bool>(type: "boolean", nullable: false),
                    http_status = table.Column<int>(type: "integer", nullable: true),
                    https_status = table.Column<int>(type: "integer", nullable: true),
                    https_redirect = table.Column<bool>(type: "boolean", nullable: true),
                    http_title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    http_server = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    probe_error = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    probed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_assets", x => x.id);
                    table.CheckConstraint("ck_assets_value_lower", "value = lower(value) AND root_domain = lower(root_domain)");
                    table.ForeignKey(
                        name: "fk_assets_organizations_organization_id",
                        column: x => x.organization_id,
                        principalSchema: "tenancy",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "scans",
                schema: "scanning",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    module_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    sub_module_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    trigger = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    requested_by = table.Column<Guid>(type: "uuid", nullable: true),
                    identifier_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    locked_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    error_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    cancel_requested = table.Column<bool>(type: "boolean", nullable: false),
                    targets_total = table.Column<int>(type: "integer", nullable: false),
                    targets_done = table.Column<int>(type: "integer", nullable: false),
                    assets_found = table.Column<int>(type: "integer", nullable: false),
                    findings_opened = table.Column<int>(type: "integer", nullable: false),
                    findings_resolved = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scans", x => x.id);
                    table.CheckConstraint("ck_scans_attempts", "attempts >= 0 AND attempts <= 10");
                    table.CheckConstraint("ck_scans_counts", "targets_done >= 0 AND targets_total >= 0 AND assets_found >= 0 AND findings_opened >= 0 AND findings_resolved >= 0");
                    table.ForeignKey(
                        name: "fk_scans_organizations_organization_id",
                        column: x => x.organization_id,
                        principalSchema: "tenancy",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "findings",
                schema: "results",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reference = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    module_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    sub_module_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fingerprint = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    severity = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    first_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    missed_scans = table.Column<int>(type: "integer", nullable: false),
                    auto_resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status_changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status_changed_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_findings", x => x.id);
                    table.CheckConstraint("ck_findings_severity", "severity BETWEEN 0 AND 4");
                    table.ForeignKey(
                        name: "fk_findings_assets_asset_id",
                        column: x => x.asset_id,
                        principalSchema: "results",
                        principalTable: "assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_findings_organizations_organization_id",
                        column: x => x.organization_id,
                        principalSchema: "tenancy",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "whois_records",
                schema: "results",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                    domain = table.Column<string>(type: "character varying(253)", maxLength: 253, nullable: false),
                    source = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    server = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    registrar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    registrar_iana_id = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    registered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    registry_updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status_codes = table.Column<List<string>>(type: "text[]", nullable: false),
                    name_servers = table.Column<List<string>>(type: "text[]", nullable: false),
                    privacy_enabled = table.Column<bool>(type: "boolean", nullable: true),
                    dnssec_signed = table.Column<bool>(type: "boolean", nullable: true),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    previous_registrar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    previous_name_servers = table.Column<List<string>>(type: "text[]", nullable: false),
                    registrar_changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    name_servers_changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_whois_records", x => x.id);
                    table.ForeignKey(
                        name: "fk_whois_records_assets_asset_id",
                        column: x => x.asset_id,
                        principalSchema: "results",
                        principalTable: "assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_whois_records_organizations_organization_id",
                        column: x => x.organization_id,
                        principalSchema: "tenancy",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "scan_steps",
                schema: "scanning",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scan_job_id = table.Column<Guid>(type: "uuid", nullable: false),
                    step = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    target = table.Column<string>(type: "character varying(253)", maxLength: 253, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    items = table.Column<int>(type: "integer", nullable: false),
                    duration_ms = table.Column<int>(type: "integer", nullable: false),
                    error_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scan_steps", x => x.id);
                    table.ForeignKey(
                        name: "fk_scan_steps_scans_scan_job_id",
                        column: x => x.scan_job_id,
                        principalSchema: "scanning",
                        principalTable: "scans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "finding_events",
                schema: "results",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    finding_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    from_value = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    to_value = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_finding_events", x => x.id);
                    table.ForeignKey(
                        name: "fk_finding_events_findings_finding_id",
                        column: x => x.finding_id,
                        principalSchema: "results",
                        principalTable: "findings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "platform_settings",
                columns: new[] { "id", "created_at", "created_by", "description", "key", "updated_at", "updated_by", "value", "value_type" },
                values: new object[,]
                {
                    { new Guid("d88200fb-f530-8537-a494-23261cc625c8"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Manual scans allowed per organisation and module per day (1-100).", "scanning.daily-manual-limit", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "10", "Integer" },
                    { new Guid("dab5adfa-e8df-806f-8fd2-2dff605726eb"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Platform kill switch: false stops every scan at once (queued scans are skipped, running scans stop at the next target).", "scanning.enabled", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "true", "Boolean" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_assets_organization_root_domain",
                schema: "results",
                table: "assets",
                columns: new[] { "organization_id", "root_domain" });

            migrationBuilder.CreateIndex(
                name: "ix_assets_organization_state",
                schema: "results",
                table: "assets",
                columns: new[] { "organization_id", "state" });

            migrationBuilder.CreateIndex(
                name: "ux_assets_organization_kind_value",
                schema: "results",
                table: "assets",
                columns: new[] { "organization_id", "kind", "value" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_finding_events_finding_created_at",
                schema: "results",
                table: "finding_events",
                columns: new[] { "finding_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_findings_asset",
                schema: "results",
                table: "findings",
                column: "asset_id");

            migrationBuilder.CreateIndex(
                name: "ix_findings_module_first_seen",
                schema: "results",
                table: "findings",
                columns: new[] { "organization_id", "module_code", "sub_module_code", "first_seen_at" });

            migrationBuilder.CreateIndex(
                name: "ix_findings_module_severity",
                schema: "results",
                table: "findings",
                columns: new[] { "organization_id", "module_code", "sub_module_code", "severity" });

            migrationBuilder.CreateIndex(
                name: "ix_findings_module_status",
                schema: "results",
                table: "findings",
                columns: new[] { "organization_id", "module_code", "sub_module_code", "status" });

            migrationBuilder.CreateIndex(
                name: "ux_findings_organization_fingerprint",
                schema: "results",
                table: "findings",
                columns: new[] { "organization_id", "fingerprint" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_findings_reference",
                schema: "results",
                table: "findings",
                column: "reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_scan_steps_scan_created_at",
                schema: "scanning",
                table: "scan_steps",
                columns: new[] { "scan_job_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_scans_organization_module_created_at",
                schema: "scanning",
                table: "scans",
                columns: new[] { "organization_id", "module_code", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_scans_status_next_attempt_at",
                schema: "scanning",
                table: "scans",
                columns: new[] { "status", "next_attempt_at" });

            migrationBuilder.CreateIndex(
                name: "ux_scans_one_queued_per_module",
                schema: "scanning",
                table: "scans",
                columns: new[] { "organization_id", "module_code" },
                unique: true,
                filter: "status = 'Queued'");

            migrationBuilder.CreateIndex(
                name: "ix_whois_records_organization_expires_at",
                schema: "results",
                table: "whois_records",
                columns: new[] { "organization_id", "expires_at" });

            migrationBuilder.CreateIndex(
                name: "ux_whois_records_asset",
                schema: "results",
                table: "whois_records",
                column: "asset_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "finding_events",
                schema: "results");

            migrationBuilder.DropTable(
                name: "scan_steps",
                schema: "scanning");

            migrationBuilder.DropTable(
                name: "whois_records",
                schema: "results");

            migrationBuilder.DropTable(
                name: "findings",
                schema: "results");

            migrationBuilder.DropTable(
                name: "scans",
                schema: "scanning");

            migrationBuilder.DropTable(
                name: "assets",
                schema: "results");

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "platform_settings",
                keyColumn: "id",
                keyValue: new Guid("d88200fb-f530-8537-a494-23261cc625c8"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "platform_settings",
                keyColumn: "id",
                keyValue: new Guid("dab5adfa-e8df-806f-8fd2-2dff605726eb"));

            migrationBuilder.DropSequence(
                name: "finding_reference_seq",
                schema: "results");
        }
    }
}