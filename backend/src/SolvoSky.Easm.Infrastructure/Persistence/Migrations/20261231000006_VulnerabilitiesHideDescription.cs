using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// VulnIntel Vulnerabilities: the long Description column leaves the table (the expanded row already explains the
    /// problem and the fix). The text stays in the data for search, the CSV export and the row details. Hand-written
    /// data migration (the model snapshot holds the same value), therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000006_VulnerabilitiesHideDescription")]
    public partial class VulnerabilitiesHideDescription : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE catalog.column_definitions SET is_visible = false WHERE id = '034c5a9c-68ca-89d1-a471-b207b1f7ca36';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE catalog.column_definitions SET is_visible = true WHERE id = '034c5a9c-68ca-89d1-a471-b207b1f7ca36';");
        }
    }
}