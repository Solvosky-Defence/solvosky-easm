using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Brand Defense Domain Impersonation table: the IP address moves next to the Domain (Domain · IP address · AI Score ·
    /// MX · Site · Location). Hand-written data migration (the model snapshot holds the same rows), therefore no Designer
    /// file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000024_DomainImpersonationIpAfterDomain")]
    public partial class DomainImpersonationIpAfterDomain : Migration
    {
        private const string Similarity = "fbeeda27-7941-8154-8c3b-218f57b23f06";
        private const string Mx = "85085169-aa87-88b8-ad10-c586a694b436";
        private const string Ip = "b9b3b38c-4ab8-8b9e-8fb7-88dd7b14c593";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                UPDATE catalog.column_definitions SET display_order = 30 WHERE id = '{Ip}';
                UPDATE catalog.column_definitions SET display_order = 40 WHERE id = '{Similarity}';
                UPDATE catalog.column_definitions SET display_order = 50 WHERE id = '{Mx}';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                UPDATE catalog.column_definitions SET display_order = 30 WHERE id = '{Similarity}';
                UPDATE catalog.column_definitions SET display_order = 40 WHERE id = '{Mx}';
                UPDATE catalog.column_definitions SET display_order = 50 WHERE id = '{Ip}';
                """);
        }
    }
}