using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Brand Defense becomes Active with Domain Impersonation (it now scans); its other sub-modules stay Coming soon.
    /// The Domain Impersonation table gets its columns: Alert ID, Domain, Similarity, MX, Registrar and Site (symbols),
    /// hidden IP / Location / Registered on / Technique / Name servers / Page title, then Severity, Status, Detection date,
    /// Actions. The unused Favicon check column is removed.
    /// </summary>
    public partial class BrandDefenseDomainImpersonation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("8fbbcc2b-cb9e-8106-bbbf-c1ab92de1bd9"));

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("08203c6d-aad2-8e8e-a03b-8bbeb1513454"),
                columns: new[] { "display_order", "is_sortable" },
                values: new object[] { 20, false });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("2d3cd831-4220-8789-9a18-918a5e1eb30d"),
                column: "display_order",
                value: 160);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("85085169-aa87-88b8-ad10-c586a694b436"),
                columns: new[] { "display_order", "header", "is_sortable", "kind" },
                values: new object[] { 40, "MX", false, "Indicator" });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("a2f56ad6-b461-8d5c-9fba-3f385887f086"),
                columns: new[] { "display_order", "header" },
                values: new object[] { 150, "Detection date" });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("a9bda72b-a5a3-8449-a27a-97da5657a0dd"),
                columns: new[] { "display_order", "is_sortable", "is_visible" },
                values: new object[] { 80, false, false });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("b9b3b38c-4ab8-8b9e-8fb7-88dd7b14c593"),
                columns: new[] { "display_order", "is_optional", "is_sortable", "is_visible" },
                values: new object[] { 70, true, false, false });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("cf8b4b64-34b2-8157-9ff5-5582bd85e968"),
                columns: new[] { "display_order", "header" },
                values: new object[] { 130, "Severity" });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("fc921f8a-66c3-8f7c-b249-b374ca14e216"),
                column: "display_order",
                value: 140);

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "column_definitions",
                columns: new[] { "id", "created_at", "created_by", "display_order", "header", "is_optional", "is_sortable", "is_visible", "key", "kind", "sub_module_definition_id", "updated_at", "updated_by" },
                values: new object[,]
                {
                    { new Guid("1218c877-82bc-8fcc-b647-1445e9177c9a"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 50, "Registrar", false, false, true, "registrar", "Indicator", new Guid("2a7cdd74-dabe-85af-80c1-b8def918124d"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("2dd11e82-3d52-8a2e-9122-bffc47bba740"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 110, "Name servers", true, false, false, "nameservers", "Muted", new Guid("2a7cdd74-dabe-85af-80c1-b8def918124d"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("3919a586-8fb2-82e1-a8dd-06449f8de151"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 100, "Technique", true, false, false, "technique", "Muted", new Guid("2a7cdd74-dabe-85af-80c1-b8def918124d"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("85afb285-891b-8606-ae76-cfc03ace8c53"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 10, "Alert ID", false, true, true, "id", "Id", new Guid("2a7cdd74-dabe-85af-80c1-b8def918124d"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("98737a45-a8e8-890e-846e-b5ff0e133983"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 90, "Registered on", true, false, false, "registered", "Mono", new Guid("2a7cdd74-dabe-85af-80c1-b8def918124d"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("9e91c6b8-d54b-8b7a-ae5e-378f1892901c"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 60, "Site", false, false, true, "site", "Indicator", new Guid("2a7cdd74-dabe-85af-80c1-b8def918124d"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("f252bfd3-5515-8d3c-8625-817744bb4a67"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 120, "Page title", true, false, false, "title", "LongText", new Guid("2a7cdd74-dabe-85af-80c1-b8def918124d"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("fbeeda27-7941-8154-8c3b-218f57b23f06"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 30, "Similarity", false, false, true, "similarity", "Score", new Guid("2a7cdd74-dabe-85af-80c1-b8def918124d"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null }
                });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "module_definitions",
                keyColumn: "id",
                keyValue: new Guid("a3d9f7ec-2668-81d8-89cc-183c9a50e769"),
                column: "status",
                value: "Active");

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("25a78371-2bbf-892d-b957-eb05660f999b"),
                column: "status",
                value: "ComingSoon");

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("52a06f1c-a490-81ba-8eda-d32ebd36bb78"),
                column: "status",
                value: "ComingSoon");

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("6c824c56-33e3-8512-ade7-8a144c4562af"),
                column: "status",
                value: "ComingSoon");

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("6cf4dd81-d8c1-87b4-b543-12f7b0b18e94"),
                column: "status",
                value: "ComingSoon");

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("b30c06cc-4ea8-8b9b-9069-699bd97c8c3f"),
                column: "status",
                value: "ComingSoon");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("1218c877-82bc-8fcc-b647-1445e9177c9a"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("2dd11e82-3d52-8a2e-9122-bffc47bba740"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("3919a586-8fb2-82e1-a8dd-06449f8de151"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("85afb285-891b-8606-ae76-cfc03ace8c53"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("98737a45-a8e8-890e-846e-b5ff0e133983"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("9e91c6b8-d54b-8b7a-ae5e-378f1892901c"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("f252bfd3-5515-8d3c-8625-817744bb4a67"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("fbeeda27-7941-8154-8c3b-218f57b23f06"));

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("08203c6d-aad2-8e8e-a03b-8bbeb1513454"),
                columns: new[] { "display_order", "is_sortable" },
                values: new object[] { 10, true });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("2d3cd831-4220-8789-9a18-918a5e1eb30d"),
                column: "display_order",
                value: 90);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("85085169-aa87-88b8-ad10-c586a694b436"),
                columns: new[] { "display_order", "header", "is_sortable", "kind" },
                values: new object[] { 50, "MX record", true, "Muted" });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("a2f56ad6-b461-8d5c-9fba-3f385887f086"),
                columns: new[] { "display_order", "header" },
                values: new object[] { 80, "Detected date" });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("a9bda72b-a5a3-8449-a27a-97da5657a0dd"),
                columns: new[] { "display_order", "is_sortable", "is_visible" },
                values: new object[] { 30, true, true });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("b9b3b38c-4ab8-8b9e-8fb7-88dd7b14c593"),
                columns: new[] { "display_order", "is_optional", "is_sortable", "is_visible" },
                values: new object[] { 20, false, true, true });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("cf8b4b64-34b2-8157-9ff5-5582bd85e968"),
                columns: new[] { "display_order", "header" },
                values: new object[] { 60, "Risk" });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("fc921f8a-66c3-8f7c-b249-b374ca14e216"),
                column: "display_order",
                value: 70);

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "column_definitions",
                columns: new[] { "id", "created_at", "created_by", "display_order", "header", "is_optional", "is_sortable", "is_visible", "key", "kind", "sub_module_definition_id", "updated_at", "updated_by" },
                values: new object[] { new Guid("8fbbcc2b-cb9e-8106-bbbf-c1ab92de1bd9"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 40, "Favicon check", true, true, true, "favicon", "Muted", new Guid("2a7cdd74-dabe-85af-80c1-b8def918124d"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "module_definitions",
                keyColumn: "id",
                keyValue: new Guid("a3d9f7ec-2668-81d8-89cc-183c9a50e769"),
                column: "status",
                value: "ComingSoon");

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("25a78371-2bbf-892d-b957-eb05660f999b"),
                column: "status",
                value: "Active");

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("52a06f1c-a490-81ba-8eda-d32ebd36bb78"),
                column: "status",
                value: "Active");

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("6c824c56-33e3-8512-ade7-8a144c4562af"),
                column: "status",
                value: "Active");

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("6cf4dd81-d8c1-87b4-b543-12f7b0b18e94"),
                column: "status",
                value: "Active");

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("b30c06cc-4ea8-8b9b-9069-699bd97c8c3f"),
                column: "status",
                value: "Active");
        }
    }
}
