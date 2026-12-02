using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Finding history is evidence of who decided what (SEC-LOG): results.finding_events is append-only for
    /// everybody (same trigger function as the audit log) and the runtime role loses UPDATE/DELETE/TRUNCATE on it.
    /// Hand-written, no model change, therefore no Designer file. Must run after the migration that creates the
    /// AssetScope tables; the late timestamp keeps it after that one whenever it is generated in 2026.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000000_AppendOnlyFindingEvents")]
    public partial class AppendOnlyFindingEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TRIGGER trg_finding_events_append_only
                    BEFORE UPDATE OR DELETE ON results.finding_events
                    FOR EACH ROW EXECUTE FUNCTION audit.reject_change();
                CREATE TRIGGER trg_finding_events_no_truncate
                    BEFORE TRUNCATE ON results.finding_events
                    FOR EACH STATEMENT EXECUTE FUNCTION audit.reject_change();

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'easm_app') THEN
                        REVOKE UPDATE, DELETE, TRUNCATE ON results.finding_events FROM easm_app;
                    END IF;
                END
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS trg_finding_events_append_only ON results.finding_events;
                DROP TRIGGER IF EXISTS trg_finding_events_no_truncate ON results.finding_events;
                """);
        }
    }
}
