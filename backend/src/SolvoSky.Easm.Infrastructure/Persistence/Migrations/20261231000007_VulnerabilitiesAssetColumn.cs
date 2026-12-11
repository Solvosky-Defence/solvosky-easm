using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// VulnIntel Vulnerabilities table: the "IP address" column is called "Asset", and the EPSS and CVSS columns leave the
    /// table (the expanded row shows both with more detail). The values stay in the data for the CSV export and the row
    /// details. Hand-written data migration (the model snapshot holds the same values), therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000007_VulnerabilitiesAssetColumn")]
    public partial class VulnerabilitiesAssetColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE catalog.column_definitions SET header = 'Asset' WHERE id = 'f2e99cd3-1ecb-8cea-a233-b9682d515004';
                UPDATE catalog.column_definitions SET is_visible = false
                 WHERE id IN ('c0dceb2e-d0c9-80b3-8ff7-347bded9ddfc', 'c5754bdb-9781-839f-b609-b7f13f5193c4');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE catalog.column_definitions SET header = 'IP address' WHERE id = 'f2e99cd3-1ecb-8cea-a233-b9682d515004';
                UPDATE catalog.column_definitions SET is_visible = true
                 WHERE id IN ('c0dceb2e-d0c9-80b3-8ff7-347bded9ddfc', 'c5754bdb-9781-839f-b609-b7f13f5193c4');
                """);
        }
    }
}