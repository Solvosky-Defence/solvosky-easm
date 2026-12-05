using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EmailSpoofingVerdictColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("2ff6109a-34a5-8e53-accc-b3b05884e544"),
                column: "display_order",
                value: 100);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("3a819ae9-b6ed-875b-8104-981bd82ace0f"),
                column: "display_order",
                value: 40);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("67cec504-bdbb-8ee1-bdd0-c8b38f59e8d5"),
                column: "display_order",
                value: 80);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("6c2d14ac-c388-861a-ae26-1a6002d4022f"),
                column: "display_order",
                value: 90);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("780e90d6-42ab-88b8-b497-907179944da3"),
                column: "display_order",
                value: 60);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("8a25aaa7-e95f-8b3e-8e04-7623f5276cf4"),
                column: "display_order",
                value: 70);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("b860c738-0fa3-8234-b116-9de088dd720d"),
                column: "display_order",
                value: 50);

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "column_definitions",
                columns: new[] { "id", "created_at", "created_by", "display_order", "header", "is_optional", "is_sortable", "is_visible", "key", "kind", "sub_module_definition_id", "updated_at", "updated_by" },
                values: new object[] { new Guid("fb76cc79-c00e-85e6-9b34-7f9e7c8953fc"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 30, "Spoofing status", false, false, true, "spoofStatus", "Verdict", new Guid("7dadbe2b-9f9a-8752-9a92-e2e4f4ac53bc"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("fb76cc79-c00e-85e6-9b34-7f9e7c8953fc"));

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("2ff6109a-34a5-8e53-accc-b3b05884e544"),
                column: "display_order",
                value: 90);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("3a819ae9-b6ed-875b-8104-981bd82ace0f"),
                column: "display_order",
                value: 30);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("67cec504-bdbb-8ee1-bdd0-c8b38f59e8d5"),
                column: "display_order",
                value: 70);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("6c2d14ac-c388-861a-ae26-1a6002d4022f"),
                column: "display_order",
                value: 80);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("780e90d6-42ab-88b8-b497-907179944da3"),
                column: "display_order",
                value: 50);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("8a25aaa7-e95f-8b3e-8e04-7623f5276cf4"),
                column: "display_order",
                value: 60);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("b860c738-0fa3-8234-b116-9de088dd720d"),
                column: "display_order",
                value: 40);
        }
    }
}