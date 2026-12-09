using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// New sidebar order of the modules (CatalogSeed): BrandGuard, AssetScope, Email Security, InfraSight,
    /// SurfaceWatch, RepuTrac, VulnIntel, Dark Web; Threat Intelligence and Supply Chain become Hidden (not planned now,
    /// nothing is deleted). Hand-written data migration (only display_order and status of the seeded rows change; the
    /// model snapshot holds the same values), therefore no Designer file. Down restores the previous order and status.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000002_ModuleDisplayOrder")]
    public partial class ModuleDisplayOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE catalog.module_definitions AS m
                   SET display_order = o.display_order
                  FROM (VALUES
                        ('brandguard', 10), ('assetscope', 20), ('mailshield', 30), ('infrasight', 40), ('surfacewatch', 50),
                        ('reputrac', 60), ('vulnintel', 70), ('darkweb', 80), ('threatintel', 90), ('supplychain', 100)
                       ) AS o(code, display_order)
                 WHERE m.code = o.code;

                UPDATE catalog.module_definitions SET status = 'Hidden' WHERE code IN ('threatintel', 'supplychain');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE catalog.module_definitions AS m
                   SET display_order = o.display_order
                  FROM (VALUES
                        ('assetscope', 10), ('surfacewatch', 20), ('mailshield', 30), ('infrasight', 40), ('vulnintel', 50),
                        ('reputrac', 60), ('brandguard', 70), ('threatintel', 80), ('supplychain', 90), ('darkweb', 100)
                       ) AS o(code, display_order)
                 WHERE m.code = o.code;

                UPDATE catalog.module_definitions SET status = 'ComingSoon' WHERE code IN ('threatintel', 'supplychain');
                """);
        }
    }
}