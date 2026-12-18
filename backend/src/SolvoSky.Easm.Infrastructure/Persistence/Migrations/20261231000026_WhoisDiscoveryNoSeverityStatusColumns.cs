using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>WHOIS Discovery: the Severity and Status columns are no longer shown (the rows stay, hidden).</summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000026_WhoisDiscoveryNoSeverityStatusColumns")]
    public partial class WhoisDiscoveryNoSeverityStatusColumns : Migration
    {
        private const string Severity = "5af8c692-8a22-89d4-9727-cdb8f93de2b0";
        private const string Status = "b906292b-2293-8626-882a-c6aba2a6f734";

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"UPDATE catalog.column_definitions SET is_visible = false WHERE id IN ('{Severity}', '{Status}');");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"UPDATE catalog.column_definitions SET is_visible = true WHERE id IN ('{Severity}', '{Status}');");
        }
    }
}
