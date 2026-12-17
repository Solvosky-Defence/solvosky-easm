using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Audit Log records clicks as well as pages opened: audit.page_views becomes audit.ui_events with kind
    /// (PageView or Click; existing rows are page views) and label (the clicked control's visible text). viewed_at
    /// becomes occurred_at; the key and indexes are renamed to match. The app role keeps its rights (they follow the
    /// table). Hand-written (the model snapshot holds the same), therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000019_UiEvents")]
    public partial class UiEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(name: "page_views", schema: "audit", newName: "ui_events", newSchema: "audit");
            migrationBuilder.RenameColumn(name: "viewed_at", schema: "audit", table: "ui_events", newName: "occurred_at");
            migrationBuilder.Sql("ALTER TABLE audit.ui_events RENAME CONSTRAINT pk_page_views TO pk_ui_events;");
            migrationBuilder.RenameIndex(name: "ix_page_views_organization_viewed", schema: "audit", table: "ui_events", newName: "ix_ui_events_organization_occurred");
            migrationBuilder.RenameIndex(name: "ix_page_views_viewed", schema: "audit", table: "ui_events", newName: "ix_ui_events_occurred");

            migrationBuilder.AddColumn<string>(
                name: "kind",
                schema: "audit",
                table: "ui_events",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "PageView");

            migrationBuilder.AddColumn<string>(
                name: "label",
                schema: "audit",
                table: "ui_events",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM audit.ui_events WHERE kind <> 'PageView';");
            migrationBuilder.DropColumn(name: "label", schema: "audit", table: "ui_events");
            migrationBuilder.DropColumn(name: "kind", schema: "audit", table: "ui_events");
            migrationBuilder.RenameIndex(name: "ix_ui_events_occurred", schema: "audit", table: "ui_events", newName: "ix_page_views_viewed");
            migrationBuilder.RenameIndex(name: "ix_ui_events_organization_occurred", schema: "audit", table: "ui_events", newName: "ix_page_views_organization_viewed");
            migrationBuilder.Sql("ALTER TABLE audit.ui_events RENAME CONSTRAINT pk_ui_events TO pk_page_views;");
            migrationBuilder.RenameColumn(name: "occurred_at", schema: "audit", table: "ui_events", newName: "viewed_at");
            migrationBuilder.RenameTable(name: "ui_events", schema: "audit", newName: "page_views", newSchema: "audit");
        }
    }
}