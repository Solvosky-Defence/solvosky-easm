using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Module tables: the "Domain" / "Domain name" column is called "Asset" in every sub-module that has one (Whois
    /// WatchGuard, Header Health, CertPulse, Email Security, Tech Stack, IP Tracking, Library Scanner, Admin Portal,
    /// Domain Reputation). Three columns leave their table and stay in the data: Mail Security "Issue", Tech Stack
    /// "Version status", and Header Health "Impact" (shown in the expanded row instead). Hand-written data migration
    /// (the model snapshot holds the same values), therefore no Designer file.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000011_AssetColumnsAndHiddenDetails")]
    public partial class AssetColumnsAndHiddenDetails : Migration
    {
        private const string AssetColumns = """
            '0e1a460f-de1e-8fc2-817e-7a360883ab02', '5ece03c2-64ef-8df8-b69e-78702d0e501e', '307b0f8e-75c9-8bdb-8669-344a3e27652b',
            'f6debbb9-bf65-884f-b76d-878a044a17c7', '338e9ee7-c885-8949-83e3-ee808d7e428b', '06070dfc-d910-87ce-a4f7-fdad7a5f3c1d',
            '899be6c9-7907-8c67-8b22-32dcf745ffb8', 'adb127d5-cd68-8cbe-9a2a-9d75b757f37a', '4218d6d7-823b-8941-aade-cc5cef21eaa5'
            """;

        private const string LibraryAndPortalColumns = "'e61ca5ce-d571-8c00-bd8c-a22a4d141dfd', '6fbb719f-d2ab-8db7-972a-fe054c821e73'";

        private const string HiddenColumns = "'e4f80cdb-9b42-8971-a262-ca48dad4211c', '251d234f-c02a-860b-9192-52298ffc965c', '0a2041f1-7343-88d8-99d3-0081491ffbdf'";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                UPDATE catalog.column_definitions SET header = 'Asset' WHERE id IN ({AssetColumns}, {LibraryAndPortalColumns});
                UPDATE catalog.column_definitions SET is_visible = false WHERE id IN ({HiddenColumns});
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                UPDATE catalog.column_definitions SET header = 'Domain' WHERE id IN ({AssetColumns});
                UPDATE catalog.column_definitions SET header = 'Domain name' WHERE id IN ({LibraryAndPortalColumns});
                UPDATE catalog.column_definitions SET is_visible = true WHERE id IN ({HiddenColumns});
                """);
        }
    }
}