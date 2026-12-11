using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// VulnIntel Vulnerabilities table: a Vendor column (the company that makes the software) between Asset and CVE ID;
    /// the columns after it move one place on. Hand-written data migration (the model snapshot holds the same rows),
    /// therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000008_VulnerabilitiesVendorColumn")]
    public partial class VulnerabilitiesVendorColumn : Migration
    {
        private const string SubModule = "f28b26b0-9e4f-858b-aea7-748ddea2f109";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                UPDATE catalog.column_definitions SET display_order = display_order + 10
                 WHERE sub_module_definition_id = '{SubModule}' AND display_order >= 30;
                INSERT INTO catalog.column_definitions
                    (id, sub_module_definition_id, key, header, kind, display_order, is_optional, is_sortable, is_visible, created_at, updated_at)
                VALUES
                    ('305cd3b5-7213-8d34-9157-5011034ffff2', '{SubModule}', 'vendor', 'Vendor', 'Text', 30, false, false, true,
                     '2026-11-28 00:00:00+00', '2026-11-28 00:00:00+00')
                ON CONFLICT (id) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                DELETE FROM catalog.column_definitions WHERE id = '305cd3b5-7213-8d34-9157-5011034ffff2';
                UPDATE catalog.column_definitions SET display_order = display_order - 10
                 WHERE sub_module_definition_id = '{SubModule}' AND display_order >= 40;
                """);
        }
    }
}