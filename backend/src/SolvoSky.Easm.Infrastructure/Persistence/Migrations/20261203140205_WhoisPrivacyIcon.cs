using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WhoisPrivacyIcon : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("c0bb11b1-330a-83ff-a637-14ffe65c604e"),
                column: "kind",
                value: "Privacy");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("c0bb11b1-330a-83ff-a637-14ffe65c604e"),
                column: "kind",
                value: "Muted");
        }
    }
}