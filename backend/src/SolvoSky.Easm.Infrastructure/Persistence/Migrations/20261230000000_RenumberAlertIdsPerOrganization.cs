using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// One-time conversion of existing Alert IDs to the per-organisation format (AS-SD-2612-0001): numbered per
    /// organisation and sub-module in order of first detection, year and month of first detection (India time), and
    /// the counters set to the numbers used. Hand-written data migration, no model change, therefore no Designer file.
    /// Must run after the migration that creates results.finding_counters (generated 2026-12-02); the late timestamp
    /// keeps it after that one.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261230000000_RenumberAlertIdsPerOrganization")]
    public partial class RenumberAlertIdsPerOrganization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                WITH numbered AS (
                    SELECT id,
                           CASE sub_module_code
                               WHEN 'subdomain-mapper' THEN 'AS-SD'
                               WHEN 'whois-watchguard' THEN 'AS-WH'
                           END AS prefix,
                           to_char(first_seen_at AT TIME ZONE 'Asia/Kolkata', 'YYMM') AS year_month,
                           row_number() OVER (PARTITION BY organization_id, sub_module_code ORDER BY first_seen_at, id) AS number
                      FROM results.findings
                )
                UPDATE results.findings f
                   SET reference = n.prefix || '-' || n.year_month || '-' || lpad(n.number::text, 4, '0')
                  FROM numbered n
                 WHERE f.id = n.id AND n.prefix IS NOT NULL;

                INSERT INTO results.finding_counters (organization_id, sub_module_code, last_value)
                SELECT organization_id, sub_module_code, count(*)
                  FROM results.findings
                 GROUP BY organization_id, sub_module_code
                ON CONFLICT (organization_id, sub_module_code)
                DO UPDATE SET last_value = GREATEST(results.finding_counters.last_value, EXCLUDED.last_value);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Old Alert IDs are not restored (they were platform-wide numbers); the new ones stay valid.
        }
    }
}
