using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PerOrganizationAlertIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_findings_reference",
                schema: "results",
                table: "findings");

            migrationBuilder.DropSequence(
                name: "finding_reference_seq",
                schema: "results");

            migrationBuilder.CreateTable(
                name: "finding_counters",
                schema: "results",
                columns: table => new
                {
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sub_module_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    last_value = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_finding_counters", x => new { x.organization_id, x.sub_module_code });
                    table.CheckConstraint("ck_finding_counters_last_value", "last_value >= 0");
                    table.ForeignKey(
                        name: "fk_finding_counters_organizations_organization_id",
                        column: x => x.organization_id,
                        principalSchema: "tenancy",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ux_findings_organization_reference",
                schema: "results",
                table: "findings",
                columns: new[] { "organization_id", "reference" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "finding_counters",
                schema: "results");

            migrationBuilder.DropIndex(
                name: "ux_findings_organization_reference",
                schema: "results",
                table: "findings");

            migrationBuilder.CreateSequence(
                name: "finding_reference_seq",
                schema: "results");

            migrationBuilder.CreateIndex(
                name: "ux_findings_reference",
                schema: "results",
                table: "findings",
                column: "reference",
                unique: true);
        }
    }
}