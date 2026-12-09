using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// RepuTrac goes live with IP Reputation: the module becomes Active, Domain Reputation stays Coming soon until its
    /// scanner exists, and the IP Reputation score column reads "Reputation score" (100 = clean). Hand-written data
    /// migration (only seeded values change; the model snapshot holds the same values), therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000003_RepuTracIpReputation")]
    public partial class RepuTracIpReputation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE catalog.module_definitions SET status = 'Active' WHERE code = 'reputrac';
                UPDATE catalog.sub_module_definitions SET status = 'ComingSoon' WHERE code = 'domain-reputation';
                UPDATE catalog.column_definitions SET header = 'Reputation score' WHERE id = 'd9a51bc2-9351-881a-bb0f-57de0f5761f1';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE catalog.module_definitions SET status = 'ComingSoon' WHERE code = 'reputrac';
                UPDATE catalog.sub_module_definitions SET status = 'Active' WHERE code = 'domain-reputation';
                UPDATE catalog.column_definitions SET header = 'Blacklisted score' WHERE id = 'd9a51bc2-9351-881a-bb0f-57de0f5761f1';
                """);
        }
    }
}