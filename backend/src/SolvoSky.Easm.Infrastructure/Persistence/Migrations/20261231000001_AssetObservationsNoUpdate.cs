using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Asset change history (results.asset_observations) is evidence: rows are never updated (trigger with the audit
    /// log's reject function, and the runtime role loses UPDATE/TRUNCATE). DELETE stays allowed for the Worker's
    /// retention job (1 year). Hand-written, no model change, therefore no Designer file; it must run after the
    /// generated migration that creates the table – the late timestamp keeps it after that one.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000001_AssetObservationsNoUpdate")]
    public partial class AssetObservationsNoUpdate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TRIGGER trg_asset_observations_no_update
                    BEFORE UPDATE ON results.asset_observations
                    FOR EACH ROW EXECUTE FUNCTION audit.reject_change();
                CREATE TRIGGER trg_asset_observations_no_truncate
                    BEFORE TRUNCATE ON results.asset_observations
                    FOR EACH STATEMENT EXECUTE FUNCTION audit.reject_change();

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'easm_app') THEN
                        REVOKE UPDATE, TRUNCATE ON results.asset_observations FROM easm_app;
                    END IF;
                END
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS trg_asset_observations_no_update ON results.asset_observations;
                DROP TRIGGER IF EXISTS trg_asset_observations_no_truncate ON results.asset_observations;
                """);
        }
    }
}
