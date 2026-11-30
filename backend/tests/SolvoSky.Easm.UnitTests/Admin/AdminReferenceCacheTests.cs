using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Catalog;

namespace SolvoSky.Easm.UnitTests.Admin;

public sealed class AdminReferenceCacheTests
{
    [Fact]
    public void Keys_AreReferenceDataKeys_NotOrganizationKeys()
    {
        AdminReferenceCache.IdentifierTypesKey.ToKey("dev").ShouldBe("easm:dev:ref:identifier-types:active-rules");
        AdminReferenceCache.ModuleCodesKey.ToKey("dev").ShouldBe("easm:dev:ref:modules:subscribable-codes");
    }

    [Fact]
    public void ModuleCodes_ShareTheModuleRegistryTag_SoOneInvalidationRefreshesBoth()
    {
        AdminReferenceCache.ModulesTag.ShouldBe(GetModuleRegistryHandler.CacheTag);
        AdminReferenceCache.IdentifierTypesTag.ShouldBe("ref:identifier-types");
    }

    [Fact]
    public void Options_UseTheReferenceDataLifetimes()
    {
        var options = AdminReferenceCache.Options(AdminReferenceCache.IdentifierTypesTag);

        options.Expiration.ShouldBe(TimeSpan.FromHours(1));
        options.LocalExpiration.ShouldBe(TimeSpan.FromMinutes(5));
        options.Tags.ShouldBe(new[] { "ref:identifier-types" });
    }
}