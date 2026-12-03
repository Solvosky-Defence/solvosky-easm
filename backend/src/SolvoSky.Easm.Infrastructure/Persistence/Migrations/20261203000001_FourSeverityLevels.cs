using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Four severity levels in every module (Critical, High, Medium, Low): findings stored as Info (0) become Low (1).
    /// Hand-written data change, no model change, therefore no Designer file. Its early timestamp makes it run
    /// before the generated migration that tightens ck_findings_severity to 1–4 (that would fail on 0 rows).
    /// History rows (append-only) keep the old wording.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261203000001_FourSeverityLevels")]
    public partial class FourSeverityLevels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE results.findings SET severity = 1 WHERE severity = 0;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Not reversible: which Low findings were Info is not recorded.
        }
    }
}
