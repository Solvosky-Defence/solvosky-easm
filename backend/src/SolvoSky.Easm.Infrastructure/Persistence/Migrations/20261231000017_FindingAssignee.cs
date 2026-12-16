using System;

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Findings page (SRS FR-FND-05): a finding can be assigned to a user of its organisation. results.findings gets
    /// assignee_id (null = nobody, cleared when the user is removed) and assigned_at, plus an index on assignee_id
    /// ("Assigned to me" and the foreign key). Both columns are empty for existing findings, so nothing changes for them. Hand-written (two nullable
    /// columns, one index and one foreign key; the model snapshot holds the same), therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000017_FindingAssignee")]
    public partial class FindingAssignee : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "assignee_id",
                schema: "results",
                table: "findings",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "assigned_at",
                schema: "results",
                table: "findings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_findings_assignee",
                schema: "results",
                table: "findings",
                column: "assignee_id");

            migrationBuilder.AddForeignKey(
                name: "fk_findings_users_assignee_id",
                schema: "results",
                table: "findings",
                column: "assignee_id",
                principalSchema: "identity",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_findings_users_assignee_id",
                schema: "results",
                table: "findings");

            migrationBuilder.DropIndex(
                name: "ix_findings_assignee",
                schema: "results",
                table: "findings");

            migrationBuilder.DropColumn(
                name: "assigned_at",
                schema: "results",
                table: "findings");

            migrationBuilder.DropColumn(
                name: "assignee_id",
                schema: "results",
                table: "findings");
        }
    }
}