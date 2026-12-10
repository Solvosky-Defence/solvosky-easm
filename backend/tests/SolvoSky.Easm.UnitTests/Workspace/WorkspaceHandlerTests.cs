using SolvoSky.Easm.Application.Catalog;
using SolvoSky.Easm.Application.Common.Caching;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.UnitTests.Workspace;

/// <summary>Module access and /me rules with in-memory fakes (no database).</summary>
public sealed class WorkspaceHandlerTests
{
    private static readonly Guid OrgA = Guid.NewGuid();
    private static readonly Guid OrgB = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();

    private readonly FakeQueries _queries = new();

    private static readonly ModuleDto[] Registry =
    [
        Module("assetscope"),
        Module("surfacewatch"),
        Module("mailshield"),
    ];

    private static ModuleDto Module(string code) => new(code, code, null, "icon", code, "Active", 0, []);

    private (ModuleAccess Access, GetMeHandler Me) Build(bool superAdmin, Guid? tokenOrganization, UserRole role = UserRole.OrgAdmin)
    {
        var context = new WorkspaceContext(new FakeUser(UserId, superAdmin), new FakeOrganization(tokenOrganization));
        var registry = new GetModuleRegistryHandler(new FakeRegistryReader(), new PassThroughCache());
        var access = new ModuleAccess(context, _queries, registry);
        _queries.User = new MeUserRow(UserId, "UR-2026-001", "Test User", "user@example.com", role, superAdmin ? null : OrgA);
        var me = new GetMeHandler(context, _queries, new FakePermissions(), access, new FixedClock(), new FakeSettings());
        return (access, me);
    }

    [Fact]
    public async Task OrganisationUsers_SeeOnlyTheirSubscribedModules_InRegistryOrder()
    {
        _queries.Modules[OrgA] = ["surfacewatch", "assetscope"];
        var (access, _) = Build(superAdmin: false, OrgA);

        (await access.GetAllowedModulesAsync(default)).Select(m => m.Code).ShouldBe(new[] { "assetscope", "surfacewatch" });
        (await access.EnsureEnabledAsync("SurfaceWatch", default)).Code.ShouldBe("surfacewatch");
    }

    [Fact]
    public async Task ModulesOutsideTheSubscription_AreForbidden_UnknownOnesNotFound()
    {
        _queries.Modules[OrgA] = ["assetscope"];
        var (access, _) = Build(superAdmin: false, OrgA);

        (await Should.ThrowAsync<ForbiddenException>(() => access.EnsureEnabledAsync("mailshield", default))).Code.ShouldBe("module_disabled");
        await Should.ThrowAsync<NotFoundException>(() => access.EnsureEnabledAsync("no-such-module", default));
    }

    [Fact]
    public async Task OrganisationUser_WithoutOrganisationInToken_IsRefused()
    {
        var (access, _) = Build(superAdmin: false, tokenOrganization: null);
        (await Should.ThrowAsync<ForbiddenException>(() => access.GetAllowedModulesAsync(default))).Code.ShouldBe("organization_required");
    }

    [Fact]
    public async Task SuperAdmin_WithoutOrganisation_SeesTheWholeRegistry()
    {
        var (access, _) = Build(superAdmin: true, tokenOrganization: null, UserRole.SuperAdmin);
        (await access.GetAllowedModulesAsync(default)).Count.ShouldBe(Registry.Length);
    }

    [Fact]
    public async Task Me_ReturnsOrganisationModulesAndSortedPermissions()
    {
        _queries.Modules[OrgA] = ["assetscope"];
        _queries.Organization = new MeOrganizationDto(OrgA, "ORG-2026-01", "Acme", "acme.example.com", PlanTier.Starter, SubscriptionStatus.Active, new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1), true);
        var (_, me) = Build(superAdmin: false, OrgA);

        var result = await me.HandleAsync(default);

        result.Organization!.Name.ShouldBe("Acme");
        result.Modules.ShouldBe(new[] { "assetscope" });
        result.Permissions.ShouldBe(Permissions.DefaultMatrix[UserRole.OrgAdmin].Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Me_RefusesATokenForAnotherOrganisation()
    {
        _queries.Modules[OrgB] = ["assetscope"];
        var (_, me) = Build(superAdmin: false, OrgB); // user record belongs to OrgA
        await Should.ThrowAsync<ForbiddenException>(() => me.HandleAsync(default));
    }

    [Fact]
    public async Task Me_ForSuperAdmin_HasNoOrganisation()
    {
        var (_, me) = Build(superAdmin: true, tokenOrganization: null, UserRole.SuperAdmin);
        var result = await me.HandleAsync(default);
        result.Organization.ShouldBeNull();
        result.Permissions.Count.ShouldBe(Permissions.All.Count);
    }

    [Fact]
    public async Task WatchList_NeedsAnOrganisation()
    {
        var context = new WorkspaceContext(new FakeUser(UserId, true), new FakeOrganization(null));
        (await Should.ThrowAsync<ForbiddenException>(() => new ListWatchListHandler(context, _queries).HandleAsync(new WatchListQuery(), default)))
            .Code.ShouldBe("organization_required");
        await Should.ThrowAsync<ForbiddenException>(() => new GetWatchListItemHandler(context, _queries).HandleAsync(Guid.NewGuid(), default));
    }

    [Fact]
    public async Task WatchListItem_FromAnotherOrganisation_IsNotFound()
    {
        var context = new WorkspaceContext(new FakeUser(UserId, false), new FakeOrganization(OrgA));
        await Should.ThrowAsync<NotFoundException>(() => new GetWatchListItemHandler(context, _queries).HandleAsync(Guid.NewGuid(), default));
    }

    // ── Fakes ─────────────────────────────────────────────────────────────────────────────────────────

    private sealed class FakeUser(Guid id, bool superAdmin) : ICurrentUser
    {
        public Guid? UserId => id;

        public bool IsSuperAdmin => superAdmin;
    }

    private sealed class FakeOrganization(Guid? id) : ICurrentOrganization
    {
        public Guid? OrganizationId => id;
    }

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow => new(2026, 11, 30, 6, 30, 0, TimeSpan.Zero);
    }

    private sealed class FakeSettings : IPlatformSettings
    {
        public Task<int> GetIntAsync(string key, int defaultValue, CancellationToken cancellationToken) => Task.FromResult(defaultValue);

        public Task<bool> GetBoolAsync(string key, bool defaultValue, CancellationToken cancellationToken) => Task.FromResult(defaultValue);

        public Task<string> GetStringAsync(string key, string defaultValue, CancellationToken cancellationToken) => Task.FromResult(defaultValue);
    }

    private sealed class FakePermissions : IPermissionReader
    {
        public Task<IReadOnlySet<string>> GetPermissionsAsync(UserRole role, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlySet<string>>(Permissions.DefaultMatrix[role].ToHashSet(StringComparer.Ordinal));
    }

    private sealed class FakeRegistryReader : IModuleRegistryReader
    {
        public Task<IReadOnlyList<ModuleDto>> GetVisibleModulesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ModuleDto>>(Registry);
    }

    private sealed class PassThroughCache : IAppCache
    {
        public ValueTask<T> GetOrCreateAsync<T>(CacheKey key, Func<CancellationToken, ValueTask<T>> factory, CacheEntryOptions options, CancellationToken cancellationToken = default) =>
            factory(cancellationToken);

        public ValueTask RemoveAsync(CacheKey key, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask RemoveByTagAsync(string tag, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
    }

    private sealed class FakeQueries : IWorkspaceQueries
    {
        public Dictionary<Guid, IReadOnlyList<string>> Modules { get; } = [];

        public MeUserRow? User { get; set; }

        public MeOrganizationDto? Organization { get; set; }

        public Task<MeUserRow?> GetUserAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult(User);

        public Task<MeOrganizationDto?> GetOrganizationAsync(Guid organizationId, DateOnly today, CancellationToken cancellationToken) =>
            Task.FromResult(Organization?.Id == organizationId ? Organization : null);

        public Task<IReadOnlyList<string>?> GetEnabledModulesAsync(Guid organizationId, CancellationToken cancellationToken) =>
            Task.FromResult(Modules.TryGetValue(organizationId, out var codes) ? codes : null);

        public Task<PagedResult<WatchListItemDto>> ListWatchListAsync(WatchListQuery query, CancellationToken cancellationToken) =>
            Task.FromResult(new PagedResult<WatchListItemDto>([], 1, 25, 0));

        public Task<WatchListItemDto?> GetWatchListItemAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<WatchListItemDto?>(null);
    }
}