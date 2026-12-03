using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeverityFourLevels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_findings_severity",
                schema: "results",
                table: "findings");

            migrationBuilder.AddCheckConstraint(
                name: "ck_findings_severity",
                schema: "results",
                table: "findings",
                sql: "severity BETWEEN 1 AND 4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_findings_severity",
                schema: "results",
                table: "findings");

            migrationBuilder.AddCheckConstraint(
                name: "ck_findings_severity",
                schema: "results",
                table: "findings",
                sql: "severity BETWEEN 0 AND 4");
        }
    }
}
