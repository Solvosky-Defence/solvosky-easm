using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// VulnIntel Library Scanner goes live (its scanner exists now). Hand-written data migration (only the seeded status
    /// changes; the model snapshot holds the same value), therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000010_VulnIntelLibraryScanner")]
    public partial class VulnIntelLibraryScanner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE catalog.sub_module_definitions SET status = 'Active' WHERE code = 'library-scanner';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE catalog.sub_module_definitions SET status = 'ComingSoon' WHERE code = 'library-scanner';");
        }
    }
}