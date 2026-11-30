using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Database-level protection for the audit trail (SEC-LOG, SRS FR-ADM-SUB-09):
    /// audit.entries and tenancy.subscription_events are append-only for everybody – a trigger rejects UPDATE,
    /// DELETE and TRUNCATE, and the runtime role easm_app loses those rights. The application interceptor enforces
    /// the same rule, so this is defence in depth (e.g. against SQL injection or a compromised app role).
    /// Also fills safe values into organisation rows created before the CPanel columns existed.
    /// No model change – hand-written, therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261130090000_AppendOnlyAuditTables")]
    public partial class AppendOnlyAuditTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION audit.reject_change() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'Table %.% is append-only: % is not allowed', TG_TABLE_SCHEMA, TG_TABLE_NAME, TG_OP
                        USING ERRCODE = 'insufficient_privilege';
                END
                $$;

                CREATE TRIGGER trg_entries_append_only
                    BEFORE UPDATE OR DELETE ON audit.entries
                    FOR EACH ROW EXECUTE FUNCTION audit.reject_change();
                CREATE TRIGGER trg_entries_no_truncate
                    BEFORE TRUNCATE ON audit.entries
                    FOR EACH STATEMENT EXECUTE FUNCTION audit.reject_change();

                CREATE TRIGGER trg_subscription_events_append_only
                    BEFORE UPDATE OR DELETE ON tenancy.subscription_events
                    FOR EACH ROW EXECUTE FUNCTION audit.reject_change();
                CREATE TRIGGER trg_subscription_events_no_truncate
                    BEFORE TRUNCATE ON tenancy.subscription_events
                    FOR EACH STATEMENT EXECUTE FUNCTION audit.reject_change();

                -- Least privilege: the runtime role may only read and insert (role exists in real environments,
                -- not in the throw-away test containers).
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'easm_app') THEN
                        REVOKE UPDATE, DELETE, TRUNCATE ON audit.entries, tenancy.subscription_events FROM easm_app;
                    END IF;
                END
                $$;

                -- Organisations created before the CPanel columns existed: Starter trial from their creation date.
                UPDATE tenancy.organizations SET
                    plan = CASE WHEN plan = '' THEN 'Starter' ELSE plan END,
                    term = CASE WHEN term = '' THEN 'Trial' ELSE term END,
                    subscription_status = CASE WHEN subscription_status = '' THEN 'Trial' ELSE subscription_status END,
                    onboarded_on = CASE WHEN onboarded_on = DATE '0001-01-01' THEN created_at::date ELSE onboarded_on END,
                    starts_on = CASE WHEN starts_on = DATE '0001-01-01' THEN created_at::date ELSE starts_on END,
                    ends_on = CASE WHEN ends_on = DATE '0001-01-01' THEN created_at::date + 15 ELSE ends_on END,
                    org_admin_allowance = GREATEST(org_admin_allowance, 1),
                    identifier_allowance = GREATEST(identifier_allowance, 1),
                    analyst_allowance = CASE WHEN identifier_allowance = 0 THEN 4 ELSE analyst_allowance END,
                    scanning_enabled = CASE WHEN identifier_allowance = 0 THEN true ELSE scanning_enabled END
                WHERE plan = '' OR term = '' OR subscription_status = '' OR identifier_allowance = 0;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS trg_entries_append_only ON audit.entries;
                DROP TRIGGER IF EXISTS trg_entries_no_truncate ON audit.entries;
                DROP TRIGGER IF EXISTS trg_subscription_events_append_only ON tenancy.subscription_events;
                DROP TRIGGER IF EXISTS trg_subscription_events_no_truncate ON tenancy.subscription_events;
                DROP FUNCTION IF EXISTS audit.reject_change();

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'easm_app') THEN
                        GRANT UPDATE, DELETE ON audit.entries, tenancy.subscription_events TO easm_app;
                    END IF;
                END
                $$;
                """);
        }
    }
}