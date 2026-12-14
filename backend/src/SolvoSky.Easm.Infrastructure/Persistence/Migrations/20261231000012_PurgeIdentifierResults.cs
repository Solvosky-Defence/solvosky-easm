using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// "Remove identifier and its data" (CPanel): one database function deletes every result found for one identifier
    /// of one organisation – its assets, their findings, finding history and scan links, change history and WHOIS
    /// records. Finding history stays append-only for everybody else: its trigger now lets a DELETE through only inside
    /// this function (a transaction-local flag the function sets), and the runtime role still has no DELETE right on
    /// it. The function runs as the schema owner (SECURITY DEFINER, fixed search_path), only by its two IDs, and only the
    /// runtime role may call it. Hand-written (no model change), therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000012_PurgeIdentifierResults")]
    public partial class PurgeIdentifierResults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION results.reject_finding_event_change() RETURNS trigger
                LANGUAGE plpgsql AS $fn$
                BEGIN
                    IF TG_OP = 'DELETE' AND current_setting('easm.purge_identifier', true) = 'on' THEN
                        RETURN OLD;
                    END IF;
                    RAISE EXCEPTION 'results.finding_events is append-only: % is not allowed', TG_OP
                        USING ERRCODE = 'insufficient_privilege';
                END
                $fn$;

                DROP TRIGGER IF EXISTS trg_finding_events_append_only ON results.finding_events;
                CREATE TRIGGER trg_finding_events_append_only
                    BEFORE UPDATE OR DELETE ON results.finding_events
                    FOR EACH ROW EXECUTE FUNCTION results.reject_finding_event_change();

                CREATE OR REPLACE FUNCTION results.purge_identifier_results(p_organization_id uuid, p_identifier_id uuid)
                RETURNS integer
                LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, pg_temp AS $fn$
                DECLARE
                    v_findings integer;
                BEGIN
                    IF p_organization_id IS NULL OR p_identifier_id IS NULL THEN
                        RAISE EXCEPTION 'organization and identifier are required';
                    END IF;

                    PERFORM set_config('easm.purge_identifier', 'on', true);

                    DELETE FROM results.finding_events e
                     USING results.findings f, results.assets a
                     WHERE e.finding_id = f.id AND f.asset_id = a.id
                       AND a.organization_id = p_organization_id AND a.identifier_id = p_identifier_id;

                    DELETE FROM results.finding_scans s
                     USING results.findings f, results.assets a
                     WHERE s.finding_id = f.id AND f.asset_id = a.id
                       AND a.organization_id = p_organization_id AND a.identifier_id = p_identifier_id;

                    DELETE FROM results.findings f
                     USING results.assets a
                     WHERE f.asset_id = a.id
                       AND a.organization_id = p_organization_id AND a.identifier_id = p_identifier_id;
                    GET DIAGNOSTICS v_findings = ROW_COUNT;

                    DELETE FROM results.asset_observations o
                     USING results.assets a
                     WHERE o.asset_id = a.id
                       AND a.organization_id = p_organization_id AND a.identifier_id = p_identifier_id;

                    DELETE FROM results.whois_records w
                     USING results.assets a
                     WHERE w.asset_id = a.id
                       AND a.organization_id = p_organization_id AND a.identifier_id = p_identifier_id;

                    DELETE FROM results.assets a
                     WHERE a.organization_id = p_organization_id AND a.identifier_id = p_identifier_id;

                    PERFORM set_config('easm.purge_identifier', 'off', true);
                    RETURN v_findings;
                END
                $fn$;

                REVOKE ALL ON FUNCTION results.purge_identifier_results(uuid, uuid) FROM PUBLIC;
                DO $do$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'easm_app') THEN
                        GRANT EXECUTE ON FUNCTION results.purge_identifier_results(uuid, uuid) TO easm_app;
                    END IF;
                END
                $do$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP FUNCTION IF EXISTS results.purge_identifier_results(uuid, uuid);
                DROP TRIGGER IF EXISTS trg_finding_events_append_only ON results.finding_events;
                CREATE TRIGGER trg_finding_events_append_only
                    BEFORE UPDATE OR DELETE ON results.finding_events
                    FOR EACH ROW EXECUTE FUNCTION audit.reject_change();
                DROP FUNCTION IF EXISTS results.reject_finding_event_change();
                """);
        }
    }
}