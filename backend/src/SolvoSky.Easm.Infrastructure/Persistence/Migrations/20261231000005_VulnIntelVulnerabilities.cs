using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// VulnIntel goes live with Vulnerabilities: the module becomes Active, Library Scanner and Admin Portal stay Coming
    /// soon until their scanners exist. Hand-written data migration (only seeded values change; the model snapshot holds
    /// the same values), therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000005_VulnIntelVulnerabilities")]
    public partial class VulnIntelVulnerabilities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE catalog.module_definitions SET status = 'Active' WHERE code = 'vulnintel';
                UPDATE catalog.sub_module_definitions SET status = 'ComingSoon' WHERE code IN ('library-scanner', 'admin-portal');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE catalog.module_definitions SET status = 'ComingSoon' WHERE code = 'vulnintel';
                UPDATE catalog.sub_module_definitions SET status = 'Active' WHERE code IN ('library-scanner', 'admin-portal');
                """);
        }
    }
}