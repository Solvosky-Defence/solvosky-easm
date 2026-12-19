using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AppMisconfiguration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "module_definitions",
                keyColumn: "id",
                keyValue: new Guid("5dc5f7f3-b5aa-8d1a-bd64-7faae503363e"),
                column: "description",
                value: "Known vulnerabilities, vulnerable JavaScript libraries and application misconfigurations.");

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "module_definitions",
                keyColumn: "id",
                keyValue: new Guid("7c557035-7b9c-8958-8adb-2a00d9994da8"),
                column: "description",
                value: "Exposed services, dead domains, certificates, WAF and admin exposure.");

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("b19cac77-2c8c-8f7c-bef1-e740e6c65a6d"),
                column: "status",
                value: "Hidden");

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "sub_module_definitions",
                columns: new[] { "id", "code", "created_at", "created_by", "display_order", "module_definition_id", "name", "route_key", "status", "updated_at", "updated_by" },
                values: new object[] { new Guid("f7e94a9f-1957-876b-bbe1-478bfc41a866"), "app-misconfig", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 30, new Guid("5dc5f7f3-b5aa-8d1a-bd64-7faae503363e"), "App Misconfiguration", "app-misconfig", "Active", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null });

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "column_definitions",
                columns: new[] { "id", "created_at", "created_by", "display_order", "header", "is_optional", "is_sortable", "is_visible", "key", "kind", "sub_module_definition_id", "updated_at", "updated_by" },
                values: new object[,]
                {
                    { new Guid("0a224c80-ffb3-82e7-9267-eed08ff1ab9c"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 30, "Finding", false, false, true, "finding", "Text", new Guid("f7e94a9f-1957-876b-bbe1-478bfc41a866"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("0afcf2b3-0fd8-8aef-8976-0073891afe2f"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 70, "Status", false, true, true, "status", "Status", new Guid("f7e94a9f-1957-876b-bbe1-478bfc41a866"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("19f076ec-bb59-887b-92e9-bdc862a49edc"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 40, "Category", false, false, false, "category", "Muted", new Guid("f7e94a9f-1957-876b-bbe1-478bfc41a866"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("25efef6e-9c81-8e20-b66a-4ed0916e8445"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 60, "Severity", false, true, true, "severity", "Severity", new Guid("f7e94a9f-1957-876b-bbe1-478bfc41a866"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("5289b47a-d408-88b5-aa53-d2d5f866c285"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 20, "Domain", false, true, true, "domain", "Domain", new Guid("f7e94a9f-1957-876b-bbe1-478bfc41a866"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("68165cac-1ab1-8d5b-b02e-c4ce143d99b9"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 10, "Alert ID", false, true, true, "id", "Id", new Guid("f7e94a9f-1957-876b-bbe1-478bfc41a866"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("697b9931-93ff-8dcc-a30b-3326b5654d26"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 80, "Detected at", true, true, true, "detected", "Date", new Guid("f7e94a9f-1957-876b-bbe1-478bfc41a866"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("aa6e9f8d-f865-8b09-bc36-6a42f39312b0"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 90, "Actions", false, false, true, "actions", "Actions", new Guid("f7e94a9f-1957-876b-bbe1-478bfc41a866"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("dbd621ab-8f21-8a58-af84-ac3d99f7d0b3"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 50, "Affected URL", false, false, false, "url", "Mono", new Guid("f7e94a9f-1957-876b-bbe1-478bfc41a866"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("0a224c80-ffb3-82e7-9267-eed08ff1ab9c"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("0afcf2b3-0fd8-8aef-8976-0073891afe2f"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("19f076ec-bb59-887b-92e9-bdc862a49edc"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("25efef6e-9c81-8e20-b66a-4ed0916e8445"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("5289b47a-d408-88b5-aa53-d2d5f866c285"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("68165cac-1ab1-8d5b-b02e-c4ce143d99b9"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("697b9931-93ff-8dcc-a30b-3326b5654d26"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("aa6e9f8d-f865-8b09-bc36-6a42f39312b0"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("dbd621ab-8f21-8a58-af84-ac3d99f7d0b3"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("f7e94a9f-1957-876b-bbe1-478bfc41a866"));

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "module_definitions",
                keyColumn: "id",
                keyValue: new Guid("5dc5f7f3-b5aa-8d1a-bd64-7faae503363e"),
                column: "description",
                value: "Known vulnerabilities and vulnerable JavaScript libraries.");

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "module_definitions",
                keyColumn: "id",
                keyValue: new Guid("7c557035-7b9c-8958-8adb-2a00d9994da8"),
                column: "description",
                value: "Exposed services, dead domains, security headers, certificates, WAF and admin exposure.");

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("b19cac77-2c8c-8f7c-bef1-e740e6c65a6d"),
                column: "status",
                value: "Active");
        }
    }
}