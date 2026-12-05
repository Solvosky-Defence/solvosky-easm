using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SurfaceWatchColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("0272e57d-59e4-8902-aa60-ff234af61f41"));

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("90c68e39-0425-84c7-954a-61f01aa8779a"),
                column: "is_sortable",
                value: false);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("abc24529-33bd-8ebd-9897-010784371a94"),
                columns: new[] { "display_order", "is_sortable" },
                values: new object[] { 60, false });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("ad9679b9-4210-8b7b-8c62-32586adbeeab"),
                columns: new[] { "display_order", "is_sortable" },
                values: new object[] { 50, false });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("c28b018e-3b16-8da4-bef7-584fbf98516d"),
                columns: new[] { "display_order", "is_sortable" },
                values: new object[] { 40, false });

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "column_definitions",
                columns: new[] { "id", "created_at", "created_by", "display_order", "header", "is_optional", "is_sortable", "is_visible", "key", "kind", "sub_module_definition_id", "updated_at", "updated_by" },
                values: new object[] { new Guid("7b0c12f6-2b78-88e3-8a25-1fe0ef37392a"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 30, "SSL", false, false, true, "ssl", "Ssl", new Guid("99b92ffa-a2bd-8a5f-9b43-8bf8dbb99dcc"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("7b0c12f6-2b78-88e3-8a25-1fe0ef37392a"));

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("90c68e39-0425-84c7-954a-61f01aa8779a"),
                column: "is_sortable",
                value: true);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("abc24529-33bd-8ebd-9897-010784371a94"),
                columns: new[] { "display_order", "is_sortable" },
                values: new object[] { 50, true });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("ad9679b9-4210-8b7b-8c62-32586adbeeab"),
                columns: new[] { "display_order", "is_sortable" },
                values: new object[] { 40, true });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("c28b018e-3b16-8da4-bef7-584fbf98516d"),
                columns: new[] { "display_order", "is_sortable" },
                values: new object[] { 30, true });

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "column_definitions",
                columns: new[] { "id", "created_at", "created_by", "display_order", "header", "is_optional", "is_sortable", "is_visible", "key", "kind", "sub_module_definition_id", "updated_at", "updated_by" },
                values: new object[] { new Guid("0272e57d-59e4-8902-aa60-ff234af61f41"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 60, "Grade", false, true, true, "grade", "Grade", new Guid("99b92ffa-a2bd-8a5f-9b43-8bf8dbb99dcc"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null });
        }
    }
}