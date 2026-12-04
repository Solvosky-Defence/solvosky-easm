using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class IpTrackingVersionColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("1a45aed5-544c-8b56-a2dd-2f8927cb764c"),
                column: "display_order",
                value: 50);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("1dd530d6-a070-8b78-b9b7-aea932fd292a"),
                column: "display_order",
                value: 70);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("2bf083e7-f951-8391-a351-da76a485a391"),
                column: "display_order",
                value: 80);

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
                keyValue: new Guid("89e2939c-301e-86a1-8c8d-914f67194d20"),
                column: "display_order",
                value: 60);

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
                column: "display_order",
                value: 90);

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "column_definitions",
                columns: new[] { "id", "created_at", "created_by", "display_order", "header", "is_optional", "is_sortable", "is_visible", "key", "kind", "sub_module_definition_id", "updated_at", "updated_by" },
                values: new object[] { new Guid("ae7a7554-1da3-8197-a959-7252085aee94"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 40, "IP version", false, false, true, "ipVersion", "Text", new Guid("33ff29bf-3953-8df4-83ff-6fdf7f9c8aa7"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("ae7a7554-1da3-8197-a959-7252085aee94"));

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("1a45aed5-544c-8b56-a2dd-2f8927cb764c"),
                column: "display_order",
                value: 40);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("1dd530d6-a070-8b78-b9b7-aea932fd292a"),
                column: "display_order",
                value: 60);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("2bf083e7-f951-8391-a351-da76a485a391"),
                column: "display_order",
                value: 70);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("32032ad9-c026-8710-b0f4-638ee1e6b916"),
                column: "display_order",
                value: 90);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("89e2939c-301e-86a1-8c8d-914f67194d20"),
                column: "display_order",
                value: 50);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("e69acebc-389f-8529-a377-643c7be4b4e4"),
                column: "display_order",
                value: 100);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("f64ed465-32a4-8654-b368-1ab001f5d32c"),
                column: "display_order",
                value: 80);
        }
    }
}