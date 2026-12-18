using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Brand Defense Domain Impersonation table: "Similarity" becomes "AI Score", and the IP address (between MX and Site)
    /// and the Location (the country's flag, between Site and Severity) are shown by default. Hand-written data
    /// migration (the model snapshot holds the same rows), therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000023_DomainImpersonationIpAndLocationColumns")]
    public partial class DomainImpersonationIpAndLocationColumns : Migration
    {
        private const string Similarity = "fbeeda27-7941-8154-8c3b-218f57b23f06";
        private const string Site = "9e91c6b8-d54b-8b7a-ae5e-378f1892901c";
        private const string Ip = "b9b3b38c-4ab8-8b9e-8fb7-88dd7b14c593";
        private const string Location = "a9bda72b-a5a3-8449-a27a-97da5657a0dd";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                UPDATE catalog.column_definitions SET header = 'AI Score' WHERE id = '{Similarity}';
                UPDATE catalog.column_definitions SET display_order = 50, header = 'IP address', is_optional = false, is_visible = true WHERE id = '{Ip}';
                UPDATE catalog.column_definitions SET display_order = 60 WHERE id = '{Site}';
                UPDATE catalog.column_definitions SET is_optional = false, is_visible = true WHERE id = '{Location}';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                UPDATE catalog.column_definitions SET header = 'Similarity' WHERE id = '{Similarity}';
                UPDATE catalog.column_definitions SET display_order = 60, header = 'IP', is_optional = true, is_visible = false WHERE id = '{Ip}';
                UPDATE catalog.column_definitions SET display_order = 50 WHERE id = '{Site}';
                UPDATE catalog.column_definitions SET is_optional = true, is_visible = false WHERE id = '{Location}';
                """);
        }
    }
}