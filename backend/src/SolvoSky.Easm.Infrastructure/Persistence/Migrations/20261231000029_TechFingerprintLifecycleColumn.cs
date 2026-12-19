using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TechFingerprintLifecycleColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("251d234f-c02a-860b-9192-52298ffc965c"),
                column: "display_order",
                value: 60);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("5e8fdf8d-a876-8387-8d44-bd182f4f858b"),
                column: "display_order",
                value: 80);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("8de3e355-730c-89dc-9472-16ceeaa8c949"),
                column: "display_order",
                value: 100);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("d0c3510e-3e9f-80f3-8a79-9fa27da6aecf"),
                column: "display_order",
                value: 90);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("de76a3f3-b6a9-828c-a7fe-27395edd2f2c"),
                column: "display_order",
                value: 70);

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "column_definitions",
                columns: new[] { "id", "created_at", "created_by", "display_order", "header", "is_optional", "is_sortable", "is_visible", "key", "kind", "sub_module_definition_id", "updated_at", "updated_by" },
                values: new object[] { new Guid("0ddf93f0-ce83-8c87-8001-d0eedccad7a3"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 50, "Lifecycle", false, false, true, "lifecycle", "Tags", new Guid("1dd45210-e77d-835c-ab62-ad85b58d7292"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("0ddf93f0-ce83-8c87-8001-d0eedccad7a3"));

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("251d234f-c02a-860b-9192-52298ffc965c"),
                column: "display_order",
                value: 50);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("5e8fdf8d-a876-8387-8d44-bd182f4f858b"),
                column: "display_order",
                value: 70);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("8de3e355-730c-89dc-9472-16ceeaa8c949"),
                column: "display_order",
                value: 90);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("d0c3510e-3e9f-80f3-8a79-9fa27da6aecf"),
                column: "display_order",
                value: 80);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("de76a3f3-b6a9-828c-a7fe-27395edd2f2c"),
                column: "display_order",
                value: 60);
        }
    }
}