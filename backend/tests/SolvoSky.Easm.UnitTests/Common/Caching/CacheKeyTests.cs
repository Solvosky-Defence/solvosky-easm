using SolvoSky.Easm.Application.Common.Caching;

namespace SolvoSky.Easm.UnitTests.Common.Caching;

public sealed class CacheKeyTests
{
    private static readonly Guid OrgA = Guid.Parse("0193a0f2-0000-7000-8000-00000000000a");
    private static readonly Guid OrgB = Guid.Parse("0193a0f2-0000-7000-8000-00000000000b");

    [Fact]
    public void OrganizationKeys_ForDifferentOrganizations_NeverCollide()
    {
        var a = CacheKey.ForOrganization(OrgA, "dashboard", "summary").ToKey("dev");
        var b = CacheKey.ForOrganization(OrgB, "dashboard", "summary").ToKey("dev");

        a.ShouldNotBe(b);
        a.ShouldBe($"easm:dev:org:{OrgA:N}:dashboard:summary");
    }

    [Fact]
    public void Keys_IncludeEnvironmentPrefix()
    {
        var key = CacheKey.ForReference("modules", "registry");

        key.ToKey("dev").ShouldNotBe(key.ToKey("prod"));
    }

    [Fact]
    public void Parameters_AreOrderIndependentAndCaseInsensitive()
    {
        var first = CacheKey.ForOrganization(OrgA, "findings", "count", ("status", "Open"), ("Severity", "High"));
        var second = CacheKey.ForOrganization(OrgA, "findings", "count", ("severity", "high"), ("status", "open"));

        first.ToKey("dev").ShouldBe(second.ToKey("dev"));
    }

    [Fact]
    public void Parameters_AreEscapedSoDifferentValuesCannotCollide()
    {
        var injected = CacheKey.ForOrganization(OrgA, "findings", "list", ("q", "a&b=c"));
        var separate = CacheKey.ForOrganization(OrgA, "findings", "list", ("b", "c"), ("q", "a"));

        injected.ToKey("dev").ShouldNotBe(separate.ToKey("dev"));
    }

    [Fact]
    public void LongParameters_AreHashedToBoundedLength()
    {
        var key = CacheKey.ForOrganization(OrgA, "findings", "list", ("search", new string('x', 500)));

        key.Parameters!.ShouldStartWith("h-");
        key.ToKey("dev").Length.ShouldBeLessThan(200);
    }

    [Fact]
    public void OrganizationKey_RequiresOrganizationId()
    {
        Should.Throw<ArgumentException>(() => CacheKey.ForOrganization(Guid.Empty, "dashboard", "summary"));
    }

    [Theory]
    [InlineData("Dashboard")]
    [InlineData("dash board")]
    [InlineData("dash:board")]
    [InlineData("")]
    public void Segments_MustBeSafe(string area)
    {
        Should.Throw<ArgumentException>(() => CacheKey.ForPlatform(area, "overview"));
    }

    [Fact]
    public void DuplicateParameterNames_AreRejected()
    {
        Should.Throw<ArgumentException>(() => CacheKey.ForPlatform("admin", "overview", ("x", 1), ("X", 2)));
    }

    [Fact]
    public void Tags_ContainOrganizationId()
    {
        CacheTags.OrganizationArea(OrgA, "findings").ShouldBe($"org:{OrgA:N}:findings");
        Should.Throw<ArgumentException>(() => CacheTags.Organization(Guid.Empty));
    }

    [Fact]
    public void EntryOptions_RejectLocalExpirationLongerThanExpiration()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new CacheEntryOptions(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)));
    }
}
