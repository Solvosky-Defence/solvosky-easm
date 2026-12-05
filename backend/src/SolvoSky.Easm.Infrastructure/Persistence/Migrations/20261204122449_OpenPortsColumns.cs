using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OpenPortsColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("072b8651-a61a-808b-b284-0f3ca36fe5a6"),
                columns: new[] { "display_order", "is_sortable" },
                values: new object[] { 40, false });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("07ce5f9c-8e96-804e-8d00-e9d9caccd175"),
                column: "display_order",
                value: 90);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("1410024f-837b-8bff-a6ba-818c913c9f96"),
                column: "display_order",
                value: 100);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("23eed213-6bda-85a6-a5d1-388007b52419"),
                columns: new[] { "display_order", "is_sortable" },
                values: new object[] { 50, false });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("2ccbcd80-a64f-8642-b1b3-57d8a3c82dc5"),
                column: "display_order",
                value: 70);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("72242cf8-38b1-86af-8ef1-7361b758d4fb"),
                columns: new[] { "display_order", "is_optional", "is_sortable" },
                values: new object[] { 60, false, false });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("d2718de4-0593-8b34-877d-1e9487811110"),
                column: "display_order",
                value: 80);

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "column_definitions",
                columns: new[] { "id", "created_at", "created_by", "display_order", "header", "is_optional", "is_sortable", "is_visible", "key", "kind", "sub_module_definition_id", "updated_at", "updated_by" },
                values: new object[] { new Guid("a19c4b82-6b34-8af0-9e09-43ce4ef0659a"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 30, "Domain", false, false, true, "hosts", "Tags", new Guid("a625d9bf-ada2-8f1e-bcac-008c9feefaba"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("a19c4b82-6b34-8af0-9e09-43ce4ef0659a"));

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("072b8651-a61a-808b-b284-0f3ca36fe5a6"),
                columns: new[] { "display_order", "is_sortable" },
                values: new object[] { 30, true });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("07ce5f9c-8e96-804e-8d00-e9d9caccd175"),
                column: "display_order",
                value: 80);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("1410024f-837b-8bff-a6ba-818c913c9f96"),
                column: "display_order",
                value: 90);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("23eed213-6bda-85a6-a5d1-388007b52419"),
                columns: new[] { "display_order", "is_sortable" },
                values: new object[] { 40, true });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("2ccbcd80-a64f-8642-b1b3-57d8a3c82dc5"),
                column: "display_order",
                value: 60);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("72242cf8-38b1-86af-8ef1-7361b758d4fb"),
                columns: new[] { "display_order", "is_optional", "is_sortable" },
                values: new object[] { 50, true, true });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("d2718de4-0593-8b34-877d-1e9487811110"),
                column: "display_order",
                value: 70);
        }
    }
}