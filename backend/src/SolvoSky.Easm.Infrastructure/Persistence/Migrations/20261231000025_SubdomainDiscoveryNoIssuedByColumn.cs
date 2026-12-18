using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>Subdomain Discovery: the "Issued by" column is no longer shown (the row stays, hidden).</summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000025_SubdomainDiscoveryNoIssuedByColumn")]
    public partial class SubdomainDiscoveryNoIssuedByColumn : Migration
    {
        private const string IssuedBy = "037adcdb-75bf-8cde-8b9e-84aebc669ec2";

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"UPDATE catalog.column_definitions SET is_visible = false WHERE id = '{IssuedBy}';");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"UPDATE catalog.column_definitions SET is_visible = true WHERE id = '{IssuedBy}';");
        }
    }
}
