using System.Net;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Domain.Catalog;
using SolvoSky.Easm.IntegrationTests.Infrastructure;

namespace SolvoSky.Easm.IntegrationTests;

/// <summary>Migrations, naming conventions, seed data and the first database-backed endpoint.</summary>
public sealed class DatabaseTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    [Fact]
    public async Task Migrations_CreateCatalogTablesWithSnakeCaseColumns()
    {
        var columns = await factory.WithDbAsync(db => db.Database
            .SqlQuery<string>($"SELECT column_name AS \"Value\" FROM information_schema.columns WHERE table_schema = 'catalog' AND table_name = 'module_definitions'")
            .ToListAsync());

        columns.ShouldContain("id");
        columns.ShouldContain("display_order");
        columns.ShouldContain("icon_key");
        columns.ShouldContain("created_at");
        columns.ShouldContain("updated_by");
        columns.ShouldAllBe(c => c == c.ToLowerInvariant());
    }

    [Fact]
    public async Task Migrations_SeedCatalogues()
    {
        var (modules, subModules, identifierTypes, permissions) = await factory.WithDbAsync(async db => (
            await db.ModuleDefinitions.CountAsync(),
            await db.SubModuleDefinitions.CountAsync(),
            await db.IdentifierTypes.CountAsync(),
            await db.Permissions.CountAsync()));

        modules.ShouldBe(10);
        subModules.ShouldBe(29); // Email Security: 3 sub-modules (was 5)
        identifierTypes.ShouldBe(9);
        permissions.ShouldBeGreaterThanOrEqualTo(20);
    }

    [Fact]
    public async Task SeedIds_AreStableAndUnique()
    {
        var ids = await factory.WithDbAsync(db => db.SubModuleDefinitions.Select(s => s.Id).ToListAsync());

        ids.Distinct().Count().ShouldBe(ids.Count);
    }

    [Fact]
    public async Task CatalogModules_ReturnsVisibleModulesInOrderWithoutHiddenOnes()
    {
        // The registry is no longer anonymous (B9): any signed-in user may read it.
        await using var app = TestAccounts.NoMfa(factory);
        using var client = TestAccounts.Client(app, await TestAccounts.SuperAdminTokenAsync(factory, app));

        using var response = await client.GetAsync("/api/v1/catalog/modules");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var modules = json.RootElement.EnumerateArray().ToList();

        var codes = modules.Select(m => m.GetProperty("code").GetString()).ToList();
        // InfraSight was merged into Asset Radar (Hidden); Dark Web & Leaks is shown last as Coming soon.
        codes.ShouldNotContain("infrasight");
        codes.ShouldNotContain("threatintel");
        codes.ShouldNotContain("supplychain");
        codes.ShouldBe(["brandguard", "assetscope", "mailshield", "surfacewatch", "reputrac", "vulnintel", "darkweb"]);

        string Name(string code) => modules.Single(m => m.GetProperty("code").GetString() == code).GetProperty("name").GetString()!;
        Name("assetscope").ShouldBe("Asset Radar");
        Name("surfacewatch").ShouldBe("Surface Intelligence");
        Name("darkweb").ShouldBe("Dark Web & Leaks");

        var surfaceWatch = modules.Single(m => m.GetProperty("code").GetString() == "surfacewatch");
        surfaceWatch.GetProperty("status").GetString().ShouldBe(nameof(CatalogStatus.Active));
        surfaceWatch.GetProperty("subModules").GetArrayLength().ShouldBe(6);

        // Moved sub-modules: Tech Fingerprint and IP History under Asset Radar, Admin Exposure under Surface Intelligence.
        static List<string?> Subs(JsonElement module) =>
            module.GetProperty("subModules").EnumerateArray().Select(s => s.GetProperty("code").GetString()).ToList();
        Subs(modules.Single(m => m.GetProperty("code").GetString() == "assetscope"))
            .ShouldBe(["subdomain-mapper", "whois-watchguard", "historic-ip", "tech-stack"]);
        Subs(surfaceWatch).Last().ShouldBe("admin-portal");
        Subs(modules.Single(m => m.GetProperty("code").GetString() == "vulnintel")).ShouldBe(["vulnerabilities", "library-scanner"]);
    }

    [Fact]
    public async Task Migrations_SeedColumnDefinitionsForEverySubModule()
    {
        var (subModulesWithoutColumns, duplicateKeys) = await factory.WithDbAsync(async db => (
            await db.SubModuleDefinitions.CountAsync(s => !s.Columns.Any()),
            await db.ColumnDefinitions
                .GroupBy(c => new { c.SubModuleDefinitionId, c.Key })
                .CountAsync(g => g.Count() > 1)));

        subModulesWithoutColumns.ShouldBe(0);
        duplicateKeys.ShouldBe(0);
    }

    [Fact]
    public async Task CatalogModules_ReturnsColumnsInDisplayOrder()
    {
        // The registry is no longer anonymous (B9): any signed-in user may read it.
        await using var app = TestAccounts.NoMfa(factory);
        using var client = TestAccounts.Client(app, await TestAccounts.SuperAdminTokenAsync(factory, app));

        using var json = JsonDocument.Parse(await client.GetStringAsync("/api/v1/catalog/modules"));
        var openPorts = json.RootElement.EnumerateArray()
            .Single(m => m.GetProperty("code").GetString() == "surfacewatch")
            .GetProperty("subModules").EnumerateArray()
            .Single(s => s.GetProperty("code").GetString() == "open-ports");

        var columns = openPorts.GetProperty("columns").EnumerateArray().ToList();
        columns.Select(c => c.GetProperty("key").GetString())
            .ShouldBe(new[] { "id", "asset", "hosts", "port", "service", "protocol", "severity", "status", "detected", "actions" }); // same ending in every table

        var port = columns.Single(c => c.GetProperty("key").GetString() == "port");
        port.GetProperty("kind").GetString().ShouldBe("monoStrong");
        port.GetProperty("isSortable").GetBoolean().ShouldBeFalse(); // evidence columns are not sortable on the server
        columns.Single(c => c.GetProperty("key").GetString() == "hosts").GetProperty("kind").GetString().ShouldBe("tags");
        columns.Single(c => c.GetProperty("key").GetString() == "asset").GetProperty("isSortable").GetBoolean().ShouldBeTrue();
        columns.Single(c => c.GetProperty("key").GetString() == "actions").GetProperty("isSortable").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task CatalogModules_SecondCallIsServedConsistently()
    {
        // The registry is no longer anonymous (B9): any signed-in user may read it.
        await using var app = TestAccounts.NoMfa(factory);
        using var client = TestAccounts.Client(app, await TestAccounts.SuperAdminTokenAsync(factory, app));

        var first = await client.GetStringAsync("/api/v1/catalog/modules");
        var second = await client.GetStringAsync("/api/v1/catalog/modules");

        second.ShouldBe(first);
    }
}