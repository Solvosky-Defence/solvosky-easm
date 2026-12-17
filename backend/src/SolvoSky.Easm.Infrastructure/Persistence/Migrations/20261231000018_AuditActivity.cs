using System;

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Users → Activity (the organisation's audit log): audit.entries gets ip_address, the client address of the
    /// request behind each new event (existing rows keep null, shown as "—"), and the new audit.page_views table holds
    /// the workspace pages users open. Page views are not append-only: the Worker deletes them after the retention
    /// period, and they go with the organisation's data purge. No foreign keys, like the audit log. Hand-written
    /// (the model snapshot holds the same), therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000018_AuditActivity")]
    public partial class AuditActivity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ip_address",
                schema: "audit",
                table: "entries",
                type: "character varying(45)",
                maxLength: 45,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "page_views",
                schema: "audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    path = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    title = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ip_address = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    viewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_page_views", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_page_views_organization_viewed",
                schema: "audit",
                table: "page_views",
                columns: new[] { "organization_id", "viewed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_page_views_viewed",
                schema: "audit",
                table: "page_views",
                column: "viewed_at");

            // The runtime role reads, adds and (retention, purge) deletes page views. Explicit, so the grant also
            // exists when the script is applied by another role than easm_owner (default privileges).
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'easm_app') THEN
                        GRANT SELECT, INSERT, UPDATE, DELETE ON audit.page_views TO easm_app;
                    END IF;
                END
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "page_views",
                schema: "audit");

            migrationBuilder.DropColumn(
                name: "ip_address",
                schema: "audit",
                table: "entries");
        }
    }
}