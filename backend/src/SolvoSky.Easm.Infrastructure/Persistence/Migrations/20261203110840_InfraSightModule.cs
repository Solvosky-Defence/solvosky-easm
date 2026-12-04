using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InfraSightModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("1dd530d6-a070-8b78-b9b7-aea932fd292a"),
                column: "is_sortable",
                value: false);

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
                columns: new[] { "display_order", "header", "is_optional" },
                values: new object[] { 90, "Date detected", true });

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
                keyValue: new Guid("706293f1-d23d-8098-9b7f-0b6128bc02a9"),
                column: "is_sortable",
                value: false);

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
                keyValue: new Guid("98516237-7c7e-8d44-8218-9845bda8e578"),
                column: "is_sortable",
                value: false);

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
                columns: new[] { "display_order", "header" },
                values: new object[] { 60, "Severity" });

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

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "column_definitions",
                columns: new[] { "id", "created_at", "created_by", "display_order", "header", "is_optional", "is_sortable", "is_visible", "key", "kind", "sub_module_definition_id", "updated_at", "updated_by" },
                values: new object[,]
                {
                    { new Guid("251d234f-c02a-860b-9192-52298ffc965c"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 50, "Version status", true, false, true, "versionState", "Check", new Guid("1dd45210-e77d-835c-ab62-ad85b58d7292"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("82cf7ab8-2c4f-8704-93d5-228075c81a85"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 50, "First seen", true, false, true, "firstSeen", "Date", new Guid("33ff29bf-3953-8df4-83ff-6fdf7f9c8aa7"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("e91b6640-067e-8595-9000-1e994145b3de"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 60, "Last changed", false, false, true, "lastSeen", "Date", new Guid("33ff29bf-3953-8df4-83ff-6fdf7f9c8aa7"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null }
                });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("33ff29bf-3953-8df4-83ff-6fdf7f9c8aa7"),
                column: "status",
                value: "Active");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("251d234f-c02a-860b-9192-52298ffc965c"));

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
                column: "is_sortable",
                value: true);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("2bf083e7-f951-8391-a351-da76a485a391"),
                column: "display_order",
                value: 50);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("32032ad9-c026-8710-b0f4-638ee1e6b916"),
                columns: new[] { "display_order", "header", "is_optional" },
                values: new object[] { 70, "Last changed", false });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("5e8fdf8d-a876-8387-8d44-bd182f4f858b"),
                column: "display_order",
                value: 60);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("706293f1-d23d-8098-9b7f-0b6128bc02a9"),
                column: "is_sortable",
                value: true);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("8de3e355-730c-89dc-9472-16ceeaa8c949"),
                column: "display_order",
                value: 80);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("98516237-7c7e-8d44-8218-9845bda8e578"),
                column: "is_sortable",
                value: true);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("d0c3510e-3e9f-80f3-8a79-9fa27da6aecf"),
                column: "display_order",
                value: 70);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("de76a3f3-b6a9-828c-a7fe-27395edd2f2c"),
                columns: new[] { "display_order", "header" },
                values: new object[] { 50, "Risk" });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("e69acebc-389f-8529-a377-643c7be4b4e4"),
                column: "display_order",
                value: 80);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("f64ed465-32a4-8654-b368-1ab001f5d32c"),
                column: "display_order",
                value: 60);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("33ff29bf-3953-8df4-83ff-6fdf7f9c8aa7"),
                column: "status",
                value: "ComingSoon");
        }
    }
}
