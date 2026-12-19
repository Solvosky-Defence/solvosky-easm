using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>IP History: the IP version is shown under the IP address, so its own column is hidden.</summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000028_IpHistoryIpVersionUnderIp")]
    public partial class IpHistoryIpVersionUnderIp : Migration
    {
        private const string IpVersion = "ae7a7554-1da3-8197-a959-7252085aee94";

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"UPDATE catalog.column_definitions SET is_visible = false WHERE id = '{IpVersion}';");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"UPDATE catalog.column_definitions SET is_visible = true WHERE id = '{IpVersion}';");
        }
    }
}