using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// "Delete organisation and all its data" (CPanel): one database function deletes every scan result of one
    /// organisation – assets, findings, finding history and scan links, change history and WHOIS records. Same rules as
    /// results.purge_identifier_results (migration 000012): the append-only finding history lets a DELETE through only
    /// inside such a function, it runs as the schema owner with a fixed search_path, by the organisation's ID only, and
    /// only the runtime role may call it. Hand-written (no model change), therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000013_PurgeOrganizationResults")]
    public partial class PurgeOrganizationResults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION results.purge_organization_results(p_organization_id uuid)
                RETURNS integer
                LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, pg_temp AS $fn$
                DECLARE
                    v_findings integer;
                BEGIN
                    IF p_organization_id IS NULL THEN
                        RAISE EXCEPTION 'organization is required';
                    END IF;

                    PERFORM set_config('easm.purge_identifier', 'on', true);

                    DELETE FROM results.finding_events e
                     USING results.findings f
                     WHERE e.finding_id = f.id AND f.organization_id = p_organization_id;

                    DELETE FROM results.finding_scans s
                     USING results.findings f
                     WHERE s.finding_id = f.id AND f.organization_id = p_organization_id;

                    DELETE FROM results.findings f WHERE f.organization_id = p_organization_id;
                    GET DIAGNOSTICS v_findings = ROW_COUNT;

                    DELETE FROM results.asset_observations o WHERE o.organization_id = p_organization_id;
                    DELETE FROM results.whois_records w WHERE w.organization_id = p_organization_id;
                    DELETE FROM results.assets a WHERE a.organization_id = p_organization_id;

                    PERFORM set_config('easm.purge_identifier', 'off', true);
                    RETURN v_findings;
                END
                $fn$;

                REVOKE ALL ON FUNCTION results.purge_organization_results(uuid) FROM PUBLIC;
                DO $do$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'easm_app') THEN
                        GRANT EXECUTE ON FUNCTION results.purge_organization_results(uuid) TO easm_app;
                    END IF;
                END
                $do$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS results.purge_organization_results(uuid);");
        }
    }
}