using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EmailSecurityModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("0164750e-3528-8836-8b0c-8ff87f41e80e"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("02e11513-c12c-841b-8087-f2de0f88ed8b"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("0a490ec1-2d59-8aad-9b7a-396359183016"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("0cbbe157-53c5-8d57-9a12-d61d02d2c728"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("0f67bbf5-1000-88b3-8f4f-5007b54a2e01"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("0fc77db2-950d-8895-839f-a111b28c16a5"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("19c7114e-f0fa-8d35-beaf-ba4854a19a67"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("2b503629-f2f7-8b2c-a4d2-8ba141e1e737"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("2edc70b4-8216-8396-8b5f-fa612307c64a"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("342026b5-21ac-8229-b5f8-d808032dfa65"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("4569bab0-033b-8b4a-bcfa-afa5750c5c32"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("4660bb35-4f26-8eee-8796-e20e8d8cc457"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("51f9be51-57fd-8b88-b390-682fea94aa39"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("55d78145-9bd0-8dbb-96d4-6329adca67f8"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("5f2ff54c-18f1-8828-8c33-c5fd4a8df9fe"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("61506af8-ec3c-8154-887c-6e7479e3b660"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("654f52c7-e0c5-876b-8c84-e25550fe22bb"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("7a75fd39-e806-881b-b5b0-06e74444b971"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("858ccc68-1941-8d70-8c15-8e429d925939"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("9c138359-67bc-876c-a0e2-f6df6d442fac"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("9fb3251c-04c3-8ac8-bab6-0c6350107c64"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("a16e8f7a-3041-888f-a4b5-35f95d131395"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("aecb2412-a722-8d67-81c0-cd0f1ad1af55"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("af2e36b0-aa53-828c-9553-c22b5dc0f7aa"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("b154cd58-bbb4-8cba-b819-9c9b6d9be5fb"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("b1eab1d3-fd34-8f6d-a494-d820a51e75f4"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("b5830bb5-ec4a-8777-9191-bf176fb1cbf6"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("c572eb5f-bfb7-8eb0-aa13-dc2c84e49928"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("d392a637-3ae9-81a1-88f2-3ef65783a5d7"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("d4137f07-d375-85b6-8bed-04222307d935"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("df657921-d061-871f-9c09-08e45a4cec1f"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("ec31f754-294f-890c-904f-92361610c336"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("ecdcb2d9-84f8-8eeb-83c9-2797ae207f19"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("f268d10b-f550-824d-be2d-e5d00bae5e20"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("f320cc4a-a12d-810e-bc34-73fd97f21597"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("fd338938-2c0e-8082-93eb-878f21f21c3c"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("1344ed1e-b4b0-8414-9d15-4a6199aa0b32"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("27a0cd77-218a-8e45-bad8-453d9f60d8aa"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("3ea859a0-4a20-808a-92af-10cf729abb6b"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("6ef36710-e3a2-86ea-a627-53e9b18e7d55"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("eea1120a-8077-851e-9a5b-3ac94db527bf"));

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "module_definitions",
                keyColumn: "id",
                keyValue: new Guid("71ba5edd-5e98-8a79-bcd2-3f60cd1067ad"),
                columns: new[] { "description", "name" },
                values: new object[] { "Email spoofing protection, mail transport security and BIMI brand records.", "Email Security" });

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "sub_module_definitions",
                columns: new[] { "id", "code", "created_at", "created_by", "display_order", "module_definition_id", "name", "route_key", "status", "updated_at", "updated_by" },
                values: new object[,]
                {
                    { new Guid("09b89598-4d59-8cf0-afff-512e8fec3265"), "mail-security", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 20, new Guid("71ba5edd-5e98-8a79-bcd2-3f60cd1067ad"), "Mail Security", "mail-security", "Active", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("7ac2e1c6-016c-8aae-8d1a-47bfe5732856"), "bimi-records", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 30, new Guid("71ba5edd-5e98-8a79-bcd2-3f60cd1067ad"), "BIMI Records", "bimi-records", "Active", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("7dadbe2b-9f9a-8752-9a92-e2e4f4ac53bc"), "email-spoofing", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 10, new Guid("71ba5edd-5e98-8a79-bcd2-3f60cd1067ad"), "Email Spoofing", "email-spoofing", "Active", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null }
                });

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "column_definitions",
                columns: new[] { "id", "created_at", "created_by", "display_order", "header", "is_optional", "is_sortable", "is_visible", "key", "kind", "sub_module_definition_id", "updated_at", "updated_by" },
                values: new object[,]
                {
                    { new Guid("04efe2c7-72f5-8ad0-beea-de058d5610f8"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 40, "Logo", true, false, true, "logo", "Mono", new Guid("7ac2e1c6-016c-8aae-8d1a-47bfe5732856"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("06070dfc-d910-87ce-a4f7-fdad7a5f3c1d"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 20, "Domain", false, true, true, "domain", "Domain", new Guid("7ac2e1c6-016c-8aae-8d1a-47bfe5732856"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("2e36b0e9-fa3e-8ddd-b5b9-cf544f425b19"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 30, "MX", false, false, true, "mx", "Check", new Guid("09b89598-4d59-8cf0-afff-512e8fec3265"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("2ecf97ee-67df-8d08-a37c-4940a0fce1bc"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 10, "Alert ID", false, true, true, "id", "Id", new Guid("7ac2e1c6-016c-8aae-8d1a-47bfe5732856"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("2ff6109a-34a5-8e53-accc-b3b05884e544"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 90, "Actions", false, false, true, "actions", "Actions", new Guid("7dadbe2b-9f9a-8752-9a92-e2e4f4ac53bc"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("338e9ee7-c885-8949-83e3-ee808d7e428b"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 20, "Domain", false, true, true, "domain", "Domain", new Guid("09b89598-4d59-8cf0-afff-512e8fec3265"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("3a819ae9-b6ed-875b-8104-981bd82ace0f"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 30, "SPF", false, false, true, "spf", "Check", new Guid("7dadbe2b-9f9a-8752-9a92-e2e4f4ac53bc"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("3ba2d6d0-8d6d-8605-bb82-e4af9d2ea529"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 40, "MTA-STS", false, false, true, "mtaSts", "Check", new Guid("09b89598-4d59-8cf0-afff-512e8fec3265"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("4c812311-e265-8625-bf39-bda142601fcb"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 70, "Status", false, true, true, "status", "Status", new Guid("7ac2e1c6-016c-8aae-8d1a-47bfe5732856"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("573bb14b-72cc-8fd1-b64d-d3895bd0f608"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 60, "Severity", false, true, true, "severity", "Severity", new Guid("7ac2e1c6-016c-8aae-8d1a-47bfe5732856"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("67cec504-bdbb-8ee1-bdd0-c8b38f59e8d5"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 70, "Status", false, true, true, "status", "Status", new Guid("7dadbe2b-9f9a-8752-9a92-e2e4f4ac53bc"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("6c2d14ac-c388-861a-ae26-1a6002d4022f"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 80, "Date detected", true, true, true, "detected", "Date", new Guid("7dadbe2b-9f9a-8752-9a92-e2e4f4ac53bc"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("6ebba2a4-723b-80b2-979e-01b916aaf7e8"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 90, "Actions", false, false, true, "actions", "Actions", new Guid("7ac2e1c6-016c-8aae-8d1a-47bfe5732856"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("7593aa2f-b3ee-8fc7-94f1-1b63faba547c"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 10, "Alert ID", false, true, true, "id", "Id", new Guid("7dadbe2b-9f9a-8752-9a92-e2e4f4ac53bc"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("77603e22-8149-8e4f-ac35-0d8ce7eaf1d6"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 100, "Date detected", true, true, true, "detected", "Date", new Guid("09b89598-4d59-8cf0-afff-512e8fec3265"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("780e90d6-42ab-88b8-b497-907179944da3"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 50, "DKIM", false, false, true, "dkim", "Check", new Guid("7dadbe2b-9f9a-8752-9a92-e2e4f4ac53bc"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("79b35223-72a1-8477-bb32-b3c325b161a0"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 50, "Certificate", true, false, true, "certificate", "Mono", new Guid("7ac2e1c6-016c-8aae-8d1a-47bfe5732856"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("86e0e0fd-c1bc-868c-853d-e73e45185061"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 80, "Date detected", true, true, true, "detected", "Date", new Guid("7ac2e1c6-016c-8aae-8d1a-47bfe5732856"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("8a25aaa7-e95f-8b3e-8e04-7623f5276cf4"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 60, "Severity", false, true, true, "severity", "Severity", new Guid("7dadbe2b-9f9a-8752-9a92-e2e4f4ac53bc"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("93037439-e91d-825c-9441-e08e12bfb62d"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 80, "Severity", false, true, true, "severity", "Severity", new Guid("09b89598-4d59-8cf0-afff-512e8fec3265"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("9aaddaf1-bbcf-840f-9306-5d2d024b5e19"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 90, "Status", false, true, true, "status", "Status", new Guid("09b89598-4d59-8cf0-afff-512e8fec3265"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("b860c738-0fa3-8234-b116-9de088dd720d"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 40, "DMARC", false, false, true, "dmarc", "Check", new Guid("7dadbe2b-9f9a-8752-9a92-e2e4f4ac53bc"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("c9b92239-e875-8560-951e-95f3fb1d2fc9"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 10, "Alert ID", false, true, true, "id", "Id", new Guid("09b89598-4d59-8cf0-afff-512e8fec3265"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("ca644fff-6a01-8f57-894c-af4ef322a35c"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 30, "BIMI version", false, false, true, "bimiVersion", "Check", new Guid("7ac2e1c6-016c-8aae-8d1a-47bfe5732856"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("e4f80cdb-9b42-8971-a262-ca48dad4211c"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 70, "Issue", true, false, true, "issue", "Text", new Guid("09b89598-4d59-8cf0-afff-512e8fec3265"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("ed0cb855-0513-85af-8cf7-147043f811eb"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 110, "Actions", false, false, true, "actions", "Actions", new Guid("09b89598-4d59-8cf0-afff-512e8fec3265"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("f0c2dfff-730d-8544-8039-52ed3a527d60"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 60, "STARTTLS", false, false, true, "starttls", "Check", new Guid("09b89598-4d59-8cf0-afff-512e8fec3265"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("f6debbb9-bf65-884f-b76d-878a044a17c7"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 20, "Domain", false, true, true, "domain", "Domain", new Guid("7dadbe2b-9f9a-8752-9a92-e2e4f4ac53bc"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("fdc8ba0e-9c01-875d-968c-b95a38d597fc"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 50, "TLS-RPT", false, false, true, "tlsRpt", "Check", new Guid("09b89598-4d59-8cf0-afff-512e8fec3265"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("04efe2c7-72f5-8ad0-beea-de058d5610f8"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("06070dfc-d910-87ce-a4f7-fdad7a5f3c1d"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("2e36b0e9-fa3e-8ddd-b5b9-cf544f425b19"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("2ecf97ee-67df-8d08-a37c-4940a0fce1bc"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("2ff6109a-34a5-8e53-accc-b3b05884e544"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("338e9ee7-c885-8949-83e3-ee808d7e428b"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("3a819ae9-b6ed-875b-8104-981bd82ace0f"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("3ba2d6d0-8d6d-8605-bb82-e4af9d2ea529"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("4c812311-e265-8625-bf39-bda142601fcb"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("573bb14b-72cc-8fd1-b64d-d3895bd0f608"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("67cec504-bdbb-8ee1-bdd0-c8b38f59e8d5"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("6c2d14ac-c388-861a-ae26-1a6002d4022f"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("6ebba2a4-723b-80b2-979e-01b916aaf7e8"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("7593aa2f-b3ee-8fc7-94f1-1b63faba547c"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("77603e22-8149-8e4f-ac35-0d8ce7eaf1d6"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("780e90d6-42ab-88b8-b497-907179944da3"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("79b35223-72a1-8477-bb32-b3c325b161a0"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("86e0e0fd-c1bc-868c-853d-e73e45185061"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("8a25aaa7-e95f-8b3e-8e04-7623f5276cf4"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("93037439-e91d-825c-9441-e08e12bfb62d"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("9aaddaf1-bbcf-840f-9306-5d2d024b5e19"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("b860c738-0fa3-8234-b116-9de088dd720d"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("c9b92239-e875-8560-951e-95f3fb1d2fc9"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("ca644fff-6a01-8f57-894c-af4ef322a35c"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("e4f80cdb-9b42-8971-a262-ca48dad4211c"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("ed0cb855-0513-85af-8cf7-147043f811eb"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("f0c2dfff-730d-8544-8039-52ed3a527d60"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("f6debbb9-bf65-884f-b76d-878a044a17c7"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "column_definitions",
                keyColumn: "id",
                keyValue: new Guid("fdc8ba0e-9c01-875d-968c-b95a38d597fc"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("09b89598-4d59-8cf0-afff-512e8fec3265"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("7ac2e1c6-016c-8aae-8d1a-47bfe5732856"));

            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "sub_module_definitions",
                keyColumn: "id",
                keyValue: new Guid("7dadbe2b-9f9a-8752-9a92-e2e4f4ac53bc"));

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "module_definitions",
                keyColumn: "id",
                keyValue: new Guid("71ba5edd-5e98-8a79-bcd2-3f60cd1067ad"),
                columns: new[] { "description", "name" },
                values: new object[] { "Email authentication and mail server health.", "MailShield" });

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "sub_module_definitions",
                columns: new[] { "id", "code", "created_at", "created_by", "display_order", "module_definition_id", "name", "route_key", "status", "updated_at", "updated_by" },
                values: new object[,]
                {
                    { new Guid("1344ed1e-b4b0-8414-9d15-4a6199aa0b32"), "dmarc", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 30, new Guid("71ba5edd-5e98-8a79-bcd2-3f60cd1067ad"), "DMARC Validation", "dmarc", "Active", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("27a0cd77-218a-8e45-bad8-453d9f60d8aa"), "mail-server-health", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 40, new Guid("71ba5edd-5e98-8a79-bcd2-3f60cd1067ad"), "Mail Server Health", "mail-server-health", "Active", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("3ea859a0-4a20-808a-92af-10cf729abb6b"), "dkim", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 20, new Guid("71ba5edd-5e98-8a79-bcd2-3f60cd1067ad"), "DKIM", "dkim", "Active", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("6ef36710-e3a2-86ea-a627-53e9b18e7d55"), "spf", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 10, new Guid("71ba5edd-5e98-8a79-bcd2-3f60cd1067ad"), "SPF", "spf", "Active", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("eea1120a-8077-851e-9a5b-3ac94db527bf"), "dmarc-reports", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 50, new Guid("71ba5edd-5e98-8a79-bcd2-3f60cd1067ad"), "DMARC Reports", "dmarc-reports", "ComingSoon", new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null }
                });

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "column_definitions",
                columns: new[] { "id", "created_at", "created_by", "display_order", "header", "is_optional", "is_sortable", "is_visible", "key", "kind", "sub_module_definition_id", "updated_at", "updated_by" },
                values: new object[,]
                {
                    { new Guid("0164750e-3528-8836-8b0c-8ff87f41e80e"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 80, "Actions", false, false, true, "actions", "Actions", new Guid("27a0cd77-218a-8e45-bad8-453d9f60d8aa"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("02e11513-c12c-841b-8087-f2de0f88ed8b"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 40, "Severity", false, true, true, "severity", "Severity", new Guid("eea1120a-8077-851e-9a5b-3ac94db527bf"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("0a490ec1-2d59-8aad-9b7a-396359183016"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 40, "Severity", false, true, true, "severity", "Severity", new Guid("6ef36710-e3a2-86ea-a627-53e9b18e7d55"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("0cbbe157-53c5-8d57-9a12-d61d02d2c728"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 70, "Date detected", true, true, true, "detected", "Date", new Guid("27a0cd77-218a-8e45-bad8-453d9f60d8aa"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("0f67bbf5-1000-88b3-8f4f-5007b54a2e01"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 30, "SPF record", false, false, true, "record", "Record", new Guid("6ef36710-e3a2-86ea-a627-53e9b18e7d55"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("0fc77db2-950d-8895-839f-a111b28c16a5"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 70, "Actions", false, false, true, "actions", "Actions", new Guid("3ea859a0-4a20-808a-92af-10cf729abb6b"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("19c7114e-f0fa-8d35-beaf-ba4854a19a67"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 20, "Domain", false, true, true, "domain", "Domain", new Guid("6ef36710-e3a2-86ea-a627-53e9b18e7d55"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("2b503629-f2f7-8b2c-a4d2-8ba141e1e737"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 70, "Actions", false, false, true, "actions", "Actions", new Guid("1344ed1e-b4b0-8414-9d15-4a6199aa0b32"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("2edc70b4-8216-8396-8b5f-fa612307c64a"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 60, "Date detected", true, true, true, "detected", "Date", new Guid("1344ed1e-b4b0-8414-9d15-4a6199aa0b32"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("342026b5-21ac-8229-b5f8-d808032dfa65"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 10, "Alert ID", false, true, true, "id", "Id", new Guid("6ef36710-e3a2-86ea-a627-53e9b18e7d55"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("4569bab0-033b-8b4a-bcfa-afa5750c5c32"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 60, "Date detected", true, true, true, "detected", "Date", new Guid("6ef36710-e3a2-86ea-a627-53e9b18e7d55"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("4660bb35-4f26-8eee-8796-e20e8d8cc457"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 50, "Status", false, true, true, "status", "Status", new Guid("3ea859a0-4a20-808a-92af-10cf729abb6b"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("51f9be51-57fd-8b88-b390-682fea94aa39"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 30, "Mail server", false, true, true, "server", "Mono", new Guid("27a0cd77-218a-8e45-bad8-453d9f60d8aa"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("55d78145-9bd0-8dbb-96d4-6329adca67f8"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 30, "DKIM record", false, false, true, "record", "Record", new Guid("3ea859a0-4a20-808a-92af-10cf729abb6b"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("5f2ff54c-18f1-8828-8c33-c5fd4a8df9fe"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 10, "Alert ID", false, true, true, "id", "Id", new Guid("1344ed1e-b4b0-8414-9d15-4a6199aa0b32"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("61506af8-ec3c-8154-887c-6e7479e3b660"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 10, "Alert ID", false, true, true, "id", "Id", new Guid("3ea859a0-4a20-808a-92af-10cf729abb6b"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("654f52c7-e0c5-876b-8c84-e25550fe22bb"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 60, "Date detected", true, true, true, "detected", "Date", new Guid("3ea859a0-4a20-808a-92af-10cf729abb6b"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("7a75fd39-e806-881b-b5b0-06e74444b971"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 20, "Domain", false, true, true, "domain", "Domain", new Guid("1344ed1e-b4b0-8414-9d15-4a6199aa0b32"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("858ccc68-1941-8d70-8c15-8e429d925939"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 30, "DMARC record", false, false, true, "record", "Record", new Guid("eea1120a-8077-851e-9a5b-3ac94db527bf"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("9c138359-67bc-876c-a0e2-f6df6d442fac"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 60, "Date detected", true, true, true, "detected", "Date", new Guid("eea1120a-8077-851e-9a5b-3ac94db527bf"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("9fb3251c-04c3-8ac8-bab6-0c6350107c64"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 10, "Alert ID", false, true, true, "id", "Id", new Guid("27a0cd77-218a-8e45-bad8-453d9f60d8aa"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("a16e8f7a-3041-888f-a4b5-35f95d131395"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 50, "Status", false, true, true, "status", "Status", new Guid("eea1120a-8077-851e-9a5b-3ac94db527bf"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("aecb2412-a722-8d67-81c0-cd0f1ad1af55"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 10, "Alert ID", false, true, true, "id", "Id", new Guid("eea1120a-8077-851e-9a5b-3ac94db527bf"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("af2e36b0-aa53-828c-9553-c22b5dc0f7aa"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 40, "Issue", false, true, true, "issueType", "Text", new Guid("27a0cd77-218a-8e45-bad8-453d9f60d8aa"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("b154cd58-bbb4-8cba-b819-9c9b6d9be5fb"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 70, "Actions", false, false, true, "actions", "Actions", new Guid("6ef36710-e3a2-86ea-a627-53e9b18e7d55"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("b1eab1d3-fd34-8f6d-a494-d820a51e75f4"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 50, "Status", false, true, true, "status", "Status", new Guid("1344ed1e-b4b0-8414-9d15-4a6199aa0b32"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("b5830bb5-ec4a-8777-9191-bf176fb1cbf6"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 60, "Status", false, true, true, "status", "Status", new Guid("27a0cd77-218a-8e45-bad8-453d9f60d8aa"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("c572eb5f-bfb7-8eb0-aa13-dc2c84e49928"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 50, "Severity", false, true, true, "severity", "Severity", new Guid("27a0cd77-218a-8e45-bad8-453d9f60d8aa"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("d392a637-3ae9-81a1-88f2-3ef65783a5d7"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 20, "Domain", false, true, true, "domain", "Domain", new Guid("27a0cd77-218a-8e45-bad8-453d9f60d8aa"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("d4137f07-d375-85b6-8bed-04222307d935"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 30, "DMARC record", false, false, true, "record", "Record", new Guid("1344ed1e-b4b0-8414-9d15-4a6199aa0b32"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("df657921-d061-871f-9c09-08e45a4cec1f"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 20, "Domain", false, true, true, "domain", "Domain", new Guid("3ea859a0-4a20-808a-92af-10cf729abb6b"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("ec31f754-294f-890c-904f-92361610c336"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 40, "Severity", false, true, true, "severity", "Severity", new Guid("1344ed1e-b4b0-8414-9d15-4a6199aa0b32"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("ecdcb2d9-84f8-8eeb-83c9-2797ae207f19"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 50, "Status", false, true, true, "status", "Status", new Guid("6ef36710-e3a2-86ea-a627-53e9b18e7d55"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("f268d10b-f550-824d-be2d-e5d00bae5e20"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 70, "Actions", false, false, true, "actions", "Actions", new Guid("eea1120a-8077-851e-9a5b-3ac94db527bf"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("f320cc4a-a12d-810e-bc34-73fd97f21597"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 40, "Severity", false, true, true, "severity", "Severity", new Guid("3ea859a0-4a20-808a-92af-10cf729abb6b"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                    { new Guid("fd338938-2c0e-8082-93eb-878f21f21c3c"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 20, "Domain", false, true, true, "domain", "Domain", new Guid("eea1120a-8077-851e-9a5b-3ac94db527bf"), new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null }
                });
        }
    }
}