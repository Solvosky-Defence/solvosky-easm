using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Application.WatchList.Profile;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Domain.Scope;

namespace SolvoSky.Easm.UnitTests.WatchList;

public sealed class WatchListProfileTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    private static WatchListItemDto Item(string type = "domain", VerificationStatus status = VerificationStatus.Verified) =>
        new(Guid.NewGuid(), type, "Domain", "bank.in", status, Now.AddDays(-5), Now.AddDays(-4), Now.AddHours(-1), 2, 1, WatchListAlertCounts.None);

    private static WatchListHostDto Host(params string[] ips) =>
        new(AssetState.Active, ips, ["bank.in.cdn.example."], false, 200, 200, true, "Bank", "nginx", "DigiCert Inc", Now.AddDays(60), Now);

    [Fact]
    public void Dns_SplitsIpv4AndIpv6_AndListsNameServers()
    {
        var whois = new WatchListWhoisDto("Registrar", null, null, true, false, ["NS1.EXAMPLE.NET", "ns1.example.net", "ns2.example.net"]);
        var dns = WatchListProfileRules.Dns(Host("9.9.9.9", "2606:4700:4700::1111"), whois);

        dns.A.ShouldBe(new[] { "9.9.9.9" });
        dns.Aaaa.ShouldBe(new[] { "2606:4700:4700::1111" });
        dns.Cname.ShouldBe(new[] { "bank.in.cdn.example." });
        dns.Ns.ShouldBe(new[] { "ns1.example.net", "ns2.example.net" });

        var empty = WatchListProfileRules.Dns(null, null);
        (empty.A.Count + empty.Aaaa.Count + empty.Cname.Count + empty.Ns.Count).ShouldBe(0);
    }

    [Fact]
    public void ScanHealth_UsesTheLatestFinishedScan_AndCountsTheLastThirtyDays()
    {
        var scans = new[]
        {
            new WatchListScanRow("assetscope", null, ScanStatus.Running, Now, null),
            new WatchListScanRow("assetscope", null, ScanStatus.Partial, Now.AddDays(-1), Now.AddDays(-1).AddMinutes(5)),
            new WatchListScanRow("mailshield", null, ScanStatus.Succeeded, Now.AddDays(-3), Now.AddDays(-3).AddMinutes(2)),
            new WatchListScanRow("mailshield", null, ScanStatus.Succeeded, Now.AddDays(-40), Now.AddDays(-40)),
        };

        var health = WatchListProfileRules.ScanHealth(scans, Now);

        health.LastStatus.ShouldBe(ScanStatus.Partial);
        health.LastFinishedAt.ShouldBe(Now.AddDays(-1).AddMinutes(5));
        health.ScansLast30Days.ShouldBe(3);
        WatchListProfileRules.ScanHealth([], Now).LastStatus.ShouldBeNull();
    }

    [Fact]
    public void History_ShowsAddedVerifiedScansAndDiscoveries_NewestFirst()
    {
        var item = Item();
        var scans = new[] { new WatchListScanRow("assetscope", null, ScanStatus.Succeeded, Now.AddHours(-2), Now.AddHours(-1)) };
        var hosts = new[]
        {
            new WatchListHostRow("bank.in", AssetKind.Subdomain, "www.bank.in", AssetState.Active, [], Now.AddHours(-1), Now),
            new WatchListHostRow("bank.in", AssetKind.Subdomain, "api.bank.in", AssetState.Active, [], Now.AddHours(-1), Now),
            new WatchListHostRow("bank.in", AssetKind.Subdomain, "old.bank.in", AssetState.Inactive, [], Now.AddDays(-3), Now),
            new WatchListHostRow("bank.in", AssetKind.Domain, "bank.in", AssetState.Active, [], Now.AddDays(-5), Now),
        };

        var history = WatchListProfileRules.History(item, scans, hosts, code => code == "assetscope" ? "Asset Radar" : code);

        history.Select(e => e.Kind).ShouldBe(new[] { "scan", "discovered", "discovered", "verified", "added" });
        history[0].Text.ShouldBe("Asset Radar scan completed");
        history[1].Text.ShouldBe("2 new subdomains found");
        history[2].Text.ShouldBe("New subdomain found: old.bank.in");
        history[^1].Text.ShouldBe("bank.in added to Asset Radar");
        WatchListProfileRules.History(Item(status: VerificationStatus.Pending), [], [], c => c).Select(e => e.Kind).ShouldBe(new[] { "added" });
    }

    [Fact]
    public async Task Profile_CombinesHostWhoisDnsAndScanHealth_AndHidesOtherOrganisations()
    {
        var item = Item();
        var workspace = new FakeWorkspace(item);
        var profile = new FakeProfile
        {
            Host = Host("9.9.9.9"),
            Whois = new WatchListWhoisDto("Example Registrar", null, null, null, null, ["ns1.example.net"]),
            DnsRecords = new WatchListDnsRecordsDto([new DnsRecordEntry("MX", "@", "10 mail.bank.in", 3600)], Now),
        };
        var loader = new WatchListAssetLoader(Context(), workspace);
        var handler = new GetWatchListProfileHandler(loader, profile, new FakeWatchListQueries(), new StubClock(Now));

        var dto = await handler.HandleAsync(item.Id, default);

        dto.Identifier.ShouldBe(item);
        dto.Whois!.Registrar.ShouldBe("Example Registrar");
        dto.Dns.A.ShouldBe(new[] { "9.9.9.9" });
        dto.WebHosts.ShouldBe(3);
        dto.AlertsByCheck.ShouldHaveSingleItem().Count.ShouldBe(4);
        dto.DnsRecords!.Records.ShouldHaveSingleItem().Value.ShouldBe("10 mail.bank.in");

        await Should.ThrowAsync<NotFoundException>(() => handler.HandleAsync(Guid.NewGuid(), default));
        var none = new WatchListAssetLoader(new WorkspaceContext(new TestUser(Guid.NewGuid()), new TestOrganization(null)), workspace);
        await Should.ThrowAsync<ForbiddenException>(() => new GetWatchListProfileHandler(none, profile, new FakeWatchListQueries(), new StubClock(Now)).HandleAsync(item.Id, default));
    }

    [Fact]
    public async Task Profile_OfAKeyword_HasNoHostOrWhois()
    {
        var item = Item("keyword");
        var profile = new FakeProfile { Host = Host("9.9.9.9") };
        var dto = await new GetWatchListProfileHandler(new WatchListAssetLoader(Context(), new FakeWorkspace(item)), profile, new FakeWatchListQueries(), new StubClock(Now)).HandleAsync(item.Id, default);

        dto.Host.ShouldBeNull();
        dto.Whois.ShouldBeNull();
        dto.WebHosts.ShouldBe(0);
        dto.DnsRecords.ShouldBeNull(); // only names have DNS records
    }

    [Fact]
    public async Task IpAddress_GetsItsLocation_AndLinkedDomains()
    {
        var item = Item("ip-address") with { Value = "9.9.9.9" };
        var queries = new FakeWatchListQueries();
        queries.Locations["9.9.9.9"] = new WatchListLocation("AS19281", "Quad9", "Switzerland", "Zurich");
        var loader = new WatchListAssetLoader(Context(), new FakeWorkspace(item));
        var profile = new FakeProfile { Host = Host("9.9.9.9") };

        var dto = await new GetWatchListProfileHandler(loader, profile, queries, new StubClock(Now)).HandleAsync(item.Id, default);
        dto.Location!.Network.ShouldBe("Quad9");
        dto.Whois.ShouldBeNull();

        var linked = await new ListWatchListLinkedHostsHandler(loader, profile).HandleAsync(item.Id, new WatchListLinkedHostQuery(), default);
        linked.Items.ShouldHaveSingleItem().Name.ShouldBe("dns.bank.in");

        var domain = Item();
        var none = await new ListWatchListLinkedHostsHandler(new WatchListAssetLoader(Context(), new FakeWorkspace(domain)), profile)
            .HandleAsync(domain.Id, new WatchListLinkedHostQuery(), default);
        none.TotalCount.ShouldBe(0);
    }

    [Fact]
    public void FindingQuery_ParsesAndValidatesChecks()
    {
        var validator = new WatchListFindingQueryValidator();
        var query = new WatchListFindingQuery { Checks = "surfacewatch/open-ports, reputrac/ip-reputation" };
        validator.Validate(query).IsValid.ShouldBeTrue();
        query.ParsedChecks().ShouldBe(new[] { ("surfacewatch", "open-ports"), ("reputrac", "ip-reputation") });

        validator.Validate(new WatchListFindingQuery { Checks = "surfacewatch" }).IsValid.ShouldBeFalse();
        validator.Validate(new WatchListFindingQuery { Checks = "a/b'; drop table x" }).IsValid.ShouldBeFalse();
        validator.Validate(new WatchListFindingQuery { Checks = string.Join(',', Enumerable.Repeat("a/b", 7)) }).IsValid.ShouldBeFalse();
        new WatchListFindingQuery().ParsedChecks().ShouldBeEmpty();
    }

    [Fact]
    public async Task FindingSummary_ComesFromTheAssetsFindings_AndHidesOtherOrganisations()
    {
        var item = Item();
        var profile = new FakeProfile();
        profile.Counts.Add(new WatchListFindingCountRow("vulnintel", true, FindingSeverity.High, 2));
        profile.Counts.Add(new WatchListFindingCountRow("vulnintel", false, FindingSeverity.Low, 3));
        var handler = new GetWatchListFindingSummaryHandler(new WatchListAssetLoader(Context(), new FakeWorkspace(item)), profile);

        var dto = await handler.HandleAsync(item.Id, default);
        dto.Open.High.ShouldBe(2);
        dto.Resolved.ShouldBe(3);
        dto.Modules.ShouldHaveSingleItem().Name.ShouldBe("Vulnerabilities");

        await Should.ThrowAsync<NotFoundException>(() => handler.HandleAsync(Guid.NewGuid(), default));
    }

    [Fact]
    public async Task WebSecurity_UsesTheSitesProbeAndChecks_AndHidesOtherOrganisations()
    {
        var item = Item();
        var profile = new FakeProfile { Host = Host("9.9.9.9") };
        profile.WebChecks.Add(new WatchListWebCheckRow("waflyzer", "bank.in", FindingSeverity.Low, """{"facets":{"waf":["Detected"],"vendor":["Cloudflare"]}}"""));
        var handler = new GetWatchListWebSecurityHandler(new WatchListAssetLoader(Context(), new FakeWorkspace(item)), profile, new StubClock(Now));

        var dto = await handler.HandleAsync(item.Id, default);
        dto.Firewall.Vendor.ShouldBe("Cloudflare");
        dto.Availability.State.ShouldBe("Reachable");
        dto.Certificate.Issuer.ShouldBe("DigiCert Inc");

        await Should.ThrowAsync<NotFoundException>(() => handler.HandleAsync(Guid.NewGuid(), default));
        var keyword = Item("keyword");
        var none = await new GetWatchListWebSecurityHandler(new WatchListAssetLoader(Context(), new FakeWorkspace(keyword)), profile, new StubClock(Now))
            .HandleAsync(keyword.Id, default);
        none.Availability.State.ShouldBe(WatchListWebSecurity.NotChecked); // only names have a site
    }

    [Fact]
    public void FindingQuery_AcceptsOnlyAModuleCode()
    {
        var validator = new WatchListFindingQueryValidator();
        validator.Validate(new WatchListFindingQuery { Module = "vulnintel" }).IsValid.ShouldBeTrue();
        validator.Validate(new WatchListFindingQuery { Module = "Vuln Intel" }).IsValid.ShouldBeFalse();
        validator.Validate(new WatchListFindingQuery { Module = "x'; drop table findings" }).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void FindingQuery_RejectsSortAndUnknownSeverity()
    {
        var validator = new WatchListFindingQueryValidator();
        validator.Validate(new WatchListFindingQuery { Sort = "title" }).IsValid.ShouldBeFalse();
        validator.Validate(new WatchListFindingQuery { Severity = (FindingSeverity)9 }).IsValid.ShouldBeFalse();
        validator.Validate(new WatchListFindingQuery { Severity = FindingSeverity.High }).IsValid.ShouldBeTrue();
    }

    private static WorkspaceContext Context() => new(new TestUser(Guid.NewGuid()), new TestOrganization(Guid.NewGuid()));

    private sealed class StubClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private sealed class FakeWorkspace(WatchListItemDto item) : IWorkspaceQueries
    {
        public Task<MeUserRow?> GetUserAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult<MeUserRow?>(null);

        public Task<MeOrganizationDto?> GetOrganizationAsync(Guid organizationId, DateOnly today, CancellationToken cancellationToken) =>
            Task.FromResult<MeOrganizationDto?>(null);

        public Task<IReadOnlyList<string>?> GetEnabledModulesAsync(Guid organizationId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<string>?>(null);

        public Task<PagedResult<WatchListItemDto>> ListWatchListAsync(WatchListQuery query, CancellationToken cancellationToken) =>
            Task.FromResult(new PagedResult<WatchListItemDto>([item], 1, 25, 1));

        public Task<WatchListItemDto?> GetWatchListItemAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(id == item.Id ? item : null);
    }

    private sealed class FakeProfile : IWatchListProfileQueries
    {
        public WatchListHostDto? Host { get; init; }

        public WatchListWhoisDto? Whois { get; init; }

        public Task<WatchListHostDto?> GetHostAsync(string name, CancellationToken cancellationToken) => Task.FromResult(Host);

        public Task<WatchListWhoisDto?> GetWhoisAsync(string domain, CancellationToken cancellationToken) => Task.FromResult(Whois);

        public WatchListDnsRecordsDto? DnsRecords { get; init; }

        public Task<WatchListDnsRecordsDto?> GetDnsRecordsAsync(string name, CancellationToken cancellationToken) => Task.FromResult(DnsRecords);

        public Task<int> CountWebHostsAsync(string root, CancellationToken cancellationToken) => Task.FromResult(3);

        public Task<IReadOnlyList<WatchListScanRow>> ListScansAsync(Guid identifierId, int max, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<WatchListScanRow>>([]);

        public Task<IReadOnlyList<WatchListCheckCount>> CountAlertsByCheckAsync(WatchListTarget target, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<WatchListCheckCount>>([new WatchListCheckCount("surfacewatch", "header-health", 4)]);

        public Task<PagedResult<WatchListFindingDto>> ListFindingsAsync(WatchListTarget target, WatchListFindingQuery query, CancellationToken cancellationToken) =>
            Task.FromResult(new PagedResult<WatchListFindingDto>([], 1, 25, 0));

        public List<WatchListFindingCountRow> Counts { get; } = [];

        public Task<IReadOnlyList<WatchListFindingCountRow>> CountFindingsByModuleAsync(WatchListTarget target, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<WatchListFindingCountRow>>(Counts);

        public List<WatchListWebCheckRow> WebChecks { get; } = [];

        public Task<IReadOnlyList<WatchListWebCheckRow>> ListWebChecksAsync(WatchListTarget target, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<WatchListWebCheckRow>>(WebChecks);

        public Task<IReadOnlyList<WatchListModuleInfo>> ListModulesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<WatchListModuleInfo>>([new WatchListModuleInfo("vulnintel", "Vulnerabilities", "vulnerabilities", "vulnintel", 50)]);

        public Task<PagedResult<WatchListLinkedHostDto>> ListHostsOnAddressAsync(string ip, WatchListLinkedHostQuery query, CancellationToken cancellationToken) =>
            Task.FromResult(new PagedResult<WatchListLinkedHostDto>(
                [new WatchListLinkedHostDto("dns.bank.in", "bank.in", AssetState.Active, Now, Now)], 1, 25, 1));
    }
}