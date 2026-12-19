using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PortExposureProtocolWithPort : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("72242cf8-38b1-86af-8ef1-7361b758d4fb"),
                column: "is_visible",
                value: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("72242cf8-38b1-86af-8ef1-7361b758d4fb"),
                column: "is_visible",
                value: true);
        }
    }
}