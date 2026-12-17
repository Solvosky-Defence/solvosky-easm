using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Vulnerability Radar Vulnerabilities table: the CVE ID column moves between Asset and Vendor (CVE ID and Vendor
    /// swap places). Hand-written data migration (the model snapshot holds the same rows), therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000020_VulnerabilitiesCveColumnOrder")]
    public partial class VulnerabilitiesCveColumnOrder : Migration
    {
        private const string Cve = "57aa8d6a-225a-82d2-b1ac-5aad9f943862";
        private const string Vendor = "305cd3b5-7213-8d34-9157-5011034ffff2";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                UPDATE catalog.column_definitions SET display_order = 30 WHERE id = '{Cve}';
                UPDATE catalog.column_definitions SET display_order = 40 WHERE id = '{Vendor}';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                UPDATE catalog.column_definitions SET display_order = 30 WHERE id = '{Vendor}';
                UPDATE catalog.column_definitions SET display_order = 40 WHERE id = '{Cve}';
                """);
        }
    }
}