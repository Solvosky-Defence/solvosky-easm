using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// RepuTrac Domain Reputation goes live (its scanner exists now). Hand-written data migration (only the seeded
    /// status changes; the model snapshot holds the same value), therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000004_RepuTracDomainReputation")]
    public partial class RepuTracDomainReputation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE catalog.sub_module_definitions SET status = 'Active' WHERE code = 'domain-reputation';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE catalog.sub_module_definitions SET status = 'ComingSoon' WHERE code = 'domain-reputation';");
        }
    }
}