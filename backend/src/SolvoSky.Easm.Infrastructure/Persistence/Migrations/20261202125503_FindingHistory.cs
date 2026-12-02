using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FindingHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "evidence",
                schema: "results",
                table: "findings",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "key",
                schema: "results",
                table: "findings",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "asset_observations",
                schema: "results",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scan_job_id = table.Column<Guid>(type: "uuid", nullable: true),
                    kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    data = table.Column<string>(type: "jsonb", nullable: false),
                    hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    observed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_asset_observations", x => x.id);
                    table.ForeignKey(
                        name: "fk_asset_observations_assets_asset_id",
                        column: x => x.asset_id,
                        principalSchema: "results",
                        principalTable: "assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_asset_observations_organizations_organization_id",
                        column: x => x.organization_id,
                        principalSchema: "tenancy",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_asset_observations_scans_scan_job_id",
                        column: x => x.scan_job_id,
                        principalSchema: "scanning",
                        principalTable: "scans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "finding_scans",
                schema: "results",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    finding_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scan_job_id = table.Column<Guid>(type: "uuid", nullable: false),
                    seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_finding_scans", x => x.id);
                    table.ForeignKey(
                        name: "fk_finding_scans_findings_finding_id",
                        column: x => x.finding_id,
                        principalSchema: "results",
                        principalTable: "findings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_finding_scans_organizations_organization_id",
                        column: x => x.organization_id,
                        principalSchema: "tenancy",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_finding_scans_scans_scan_job_id",
                        column: x => x.scan_job_id,
                        principalSchema: "scanning",
                        principalTable: "scans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_asset_observations_asset_kind_observed_at",
                schema: "results",
                table: "asset_observations",
                columns: new[] { "asset_id", "kind", "observed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_asset_observations_observed_at",
                schema: "results",
                table: "asset_observations",
                column: "observed_at");

            migrationBuilder.CreateIndex(
                name: "ix_asset_observations_organization_observed_at",
                schema: "results",
                table: "asset_observations",
                columns: new[] { "organization_id", "observed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_asset_observations_scan_job_id",
                schema: "results",
                table: "asset_observations",
                column: "scan_job_id");

            migrationBuilder.CreateIndex(
                name: "ix_finding_scans_organization_id",
                schema: "results",
                table: "finding_scans",
                column: "organization_id");

            migrationBuilder.CreateIndex(
                name: "ix_finding_scans_scan",
                schema: "results",
                table: "finding_scans",
                column: "scan_job_id");

            migrationBuilder.CreateIndex(
                name: "ix_finding_scans_seen_at",
                schema: "results",
                table: "finding_scans",
                column: "seen_at");

            migrationBuilder.CreateIndex(
                name: "ux_finding_scans_finding_scan",
                schema: "results",
                table: "finding_scans",
                columns: new[] { "finding_id", "scan_job_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "asset_observations",
                schema: "results");

            migrationBuilder.DropTable(
                name: "finding_scans",
                schema: "results");

            migrationBuilder.DropColumn(
                name: "evidence",
                schema: "results",
                table: "findings");

            migrationBuilder.DropColumn(
                name: "key",
                schema: "results",
                table: "findings");
        }
    }
}
