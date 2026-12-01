using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Infrastructure.Persistence.Seed;

namespace SolvoSky.Easm.UnitTests.Workspace;

/// <summary>The default role matrix (SRS 2.2) and its seed: organisation users can never hold platform rights.</summary>
public sealed class PermissionMatrixTests
{
    private static readonly string[] PlatformOnly =
    [
        Permissions.AdminPanelAccess,
        Permissions.PlatformActivityView,
        Permissions.PlatformSettingsManage,
        Permissions.OrganizationsManage,
        Permissions.OrganizationsSwitch,
        Permissions.SubscriptionsManage,
        Permissions.UsersOrgAdminCreate,
        Permissions.WatchListManage,
        Permissions.IdentifiersVerify,
        Permissions.ScansStart,
    ];

    private static IReadOnlyList<string> Of(UserRole role) => Permissions.DefaultMatrix[role];

    [Fact]
    public void SuperAdmin_HoldsEveryPermission()
    {
        Of(UserRole.SuperAdmin).ShouldBe(Permissions.All, ignoreOrder: true);
    }

    [Theory]
    [InlineData(UserRole.OrgAdmin)]
    [InlineData(UserRole.Analyst)]
    public void OrganisationRoles_NeverHoldPlatformPermissions(UserRole role)
    {
        Of(role).Intersect(PlatformOnly).ShouldBeEmpty();
    }

    [Fact]
    public void Analysts_HoldASubsetOfOrgAdmin_WithoutUserManagementOrSettings()
    {
        Of(UserRole.Analyst).ShouldBeSubsetOf(Of(UserRole.OrgAdmin));
        Of(UserRole.Analyst).ShouldNotContain(Permissions.UsersAnalystCreate);
        Of(UserRole.Analyst).ShouldNotContain(Permissions.UsersManage);
        Of(UserRole.Analyst).ShouldNotContain(Permissions.SettingsOrganizationManage);
        Of(UserRole.Analyst).ShouldNotContain(Permissions.FindingsSensitiveReveal);
        Of(UserRole.Analyst).ShouldNotContain(Permissions.PoaUpload);
    }

    [Fact]
    public void EveryRole_CanSeeFindingsAndTheWatchList()
    {
        foreach (var role in Enum.GetValues<UserRole>())
        {
            Of(role).ShouldContain(Permissions.FindingsView);
            Of(role).ShouldContain(Permissions.WatchListView);
        }
    }

    [Fact]
    public void Matrix_HasNoDuplicates_AndCoversEveryRole()
    {
        Enum.GetValues<UserRole>().ShouldAllBe(role => Permissions.DefaultMatrix.ContainsKey(role));
        foreach (var codes in Permissions.DefaultMatrix.Values)
        {
            codes.Distinct(StringComparer.Ordinal).Count().ShouldBe(codes.Count);
        }
    }

    [Fact]
    public void CodeConstants_MatchTheSeededCatalogue()
    {
        var seeded = CatalogSeed.Permissions().Select(p => (string)p.GetType().GetProperty("Code")!.GetValue(p)!).ToList();
        seeded.ShouldBe(Permissions.All, ignoreOrder: true);
    }

    [Fact]
    public void RolePermissionSeed_HasOneRowPerGrant_WithUniqueIds()
    {
        var rows = CatalogSeed.RolePermissions();
        rows.Length.ShouldBe(Permissions.DefaultMatrix.Values.Sum(v => v.Count));
        rows.Select(r => (Guid)r.GetType().GetProperty("Id")!.GetValue(r)!).Distinct().Count().ShouldBe(rows.Length);
    }
}