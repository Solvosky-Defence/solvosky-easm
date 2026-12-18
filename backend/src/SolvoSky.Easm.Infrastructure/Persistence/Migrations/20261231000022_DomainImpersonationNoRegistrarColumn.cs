using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Brand Defense Domain Impersonation table: the Registrar column is removed (the registration is in the row's
    /// evidence) and the columns after it move up one place. Hand-written data migration (the model snapshot holds the
    /// same rows), therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000022_DomainImpersonationNoRegistrarColumn")]
    public partial class DomainImpersonationNoRegistrarColumn : Migration
    {
        private const string SubModule = "2a7cdd74-dabe-85af-80c1-b8def918124d";
        private const string Registrar = "1218c877-82bc-8fcc-b647-1445e9177c9a";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                DELETE FROM catalog.column_definitions WHERE id = '{Registrar}';
                UPDATE catalog.column_definitions SET display_order = display_order - 10
                    WHERE sub_module_definition_id = '{SubModule}' AND display_order > 50;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                UPDATE catalog.column_definitions SET display_order = display_order + 10
                    WHERE sub_module_definition_id = '{SubModule}' AND display_order >= 50;
                INSERT INTO catalog.column_definitions
                    (id, created_at, display_order, header, is_optional, is_sortable, is_visible, key, kind, sub_module_definition_id, updated_at)
                VALUES ('{Registrar}', '2026-11-28T00:00:00Z', 50, 'Registrar', false, false, true, 'registrar', 'Indicator', '{SubModule}', '2026-11-28T00:00:00Z');
                """);
        }
    }
}
