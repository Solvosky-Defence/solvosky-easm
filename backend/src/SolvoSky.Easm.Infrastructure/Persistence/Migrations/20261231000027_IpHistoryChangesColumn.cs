using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class IpHistoryChangesColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("2bf083e7-f951-8391-a351-da76a485a391"),
                columns: new[] { "display_order", "is_visible" },
                values: new object[] { 90, false });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("32032ad9-c026-8710-b0f4-638ee1e6b916"),
                column: "display_order",
                value: 110);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("e69acebc-389f-8529-a377-643c7be4b4e4"),
                column: "display_order",
                value: 120);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("f64ed465-32a4-8654-b368-1ab001f5d32c"),
                columns: new[] { "display_order", "is_visible" },
                values: new object[] { 100, false });

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "column_definitions",
                columns: new[] { "id", "created_at", "created_by", "display_order", "header", "is_optional", "is_sortable", "is_visible", "key", "kind", "sub_module_definition_id", "updated_at", "updated_by" },
                values: new object[] { new Guid("fd36b88a-0921-81a6-943f-53b180965dad"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 80, "Changes", false, false, true, "changes", "Text", new Guid("33ff29bf-3953-8df4-83ff-6fdf7f9c8aa7"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("fd36b88a-0921-81a6-943f-53b180965dad"));

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("2bf083e7-f951-8391-a351-da76a485a391"),
                columns: new[] { "display_order", "is_visible" },
                values: new object[] { 80, true });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("32032ad9-c026-8710-b0f4-638ee1e6b916"),
                column: "display_order",
                value: 100);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("e69acebc-389f-8529-a377-643c7be4b4e4"),
                column: "display_order",
                value: 110);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("f64ed465-32a4-8654-b368-1ab001f5d32c"),
                columns: new[] { "display_order", "is_visible" },
                values: new object[] { 90, true });
        }
    }
}