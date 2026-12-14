using System;

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Security audit 2026-12-14 (account recovery): identity.users gets password_reset_at (last "Forgot password"
    /// reset by e-mail – the authenticator cannot also be reset by e-mail for 7 days afterwards) and mfa_reset_at (the
    /// authenticator was reset by e-mail and the new one is not confirmed yet – only the step issued after the e-mailed
    /// code may set it up). Both are empty for existing users, so nothing changes for them. Hand-written (two nullable
    /// columns, the model snapshot holds the same), therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000015_AuthRecoveryHardening")]
    public partial class AuthRecoveryHardening : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "password_reset_at",
                schema: "identity",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "mfa_reset_at",
                schema: "identity",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "mfa_reset_at", schema: "identity", table: "users");
            migrationBuilder.DropColumn(name: "password_reset_at", schema: "identity", table: "users");
        }
    }
}