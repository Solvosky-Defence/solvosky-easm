using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class IpTrackingColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("82cf7ab8-2c4f-8704-93d5-228075c81a85"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("e91b6640-067e-8595-9000-1e994145b3de"));

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("1dd530d6-a070-8b78-b9b7-aea932fd292a"),
                columns: new[] { "display_order", "header" },
                values: new object[] { 60, "Location" });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("adb127d5-cd68-8cbe-9a2a-9d75b757f37a"),
                column: "header",
                value: "Domain");

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "column_definitions",
                columns: new[] { "id", "created_at", "created_by", "display_order", "header", "is_optional", "is_sortable", "is_visible", "key", "kind", "sub_module_definition_id", "updated_at", "updated_by" },
                values: new object[,]
                {
                    { new Guid("1a45aed5-544c-8b56-a2dd-2f8927cb764c"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 40, "ASN", false, false, true, "asn", "Mono", new Guid("33ff29bf-3953-8df4-83ff-6fdf7f9c8aa7"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("89e2939c-301e-86a1-8c8d-914f67194d20"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 50, "Network", false, false, true, "provider", "Text", new Guid("33ff29bf-3953-8df4-83ff-6fdf7f9c8aa7"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null }
                });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("33ff29bf-3953-8df4-83ff-6fdf7f9c8aa7"),
                column: "name",
                value: "IP Tracking");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("1a45aed5-544c-8b56-a2dd-2f8927cb764c"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("89e2939c-301e-86a1-8c8d-914f67194d20"));

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("1dd530d6-a070-8b78-b9b7-aea932fd292a"),
                columns: new[] { "display_order", "header" },
                values: new object[] { 40, "Current location" });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("adb127d5-cd68-8cbe-9a2a-9d75b757f37a"),
                column: "header",
                value: "Domain name");

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "column_definitions",
                columns: new[] { "id", "created_at", "created_by", "display_order", "header", "is_optional", "is_sortable", "is_visible", "key", "kind", "sub_module_definition_id", "updated_at", "updated_by" },
                values: new object[,]
                {
                    { new Guid("82cf7ab8-2c4f-8704-93d5-228075c81a85"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 50, "First seen", true, false, true, "firstSeen", "Date", new Guid("33ff29bf-3953-8df4-83ff-6fdf7f9c8aa7"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("e91b6640-067e-8595-9000-1e994145b3de"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 60, "Last changed", false, false, true, "lastSeen", "Date", new Guid("33ff29bf-3953-8df4-83ff-6fdf7f9c8aa7"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null }
                });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("33ff29bf-3953-8df4-83ff-6fdf7f9c8aa7"),
                column: "name",
                value: "Historic IP");
        }
    }
}