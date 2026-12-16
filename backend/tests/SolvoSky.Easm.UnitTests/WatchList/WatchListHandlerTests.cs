using System.Text;

using FluentValidation;

using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Reports;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scope;

namespace SolvoSky.Easm.UnitTests.WatchList;

public sealed class WatchListHandlerTests
{
    private static readonly DateTimeOffset Seen = new(2026, 12, 14, 20, 0, 0, TimeSpan.Zero); // 15 Dec, 01:30 IST

    private readonly FakeWatchListQueries _queries = new();
    private readonly WatchListTarget _domain = new(Guid.NewGuid(), "domain", "bank.in", VerificationStatus.Verified, Seen);
    private readonly WatchListTarget _address = new(Guid.NewGuid(), "ip-address", "8.8.8.8", VerificationStatus.Verified);

    public WatchListHandlerTests()
    {
        _queries.Targets.AddRange([_domain, _address]);
        _queries.Hosts.AddRange(
        [
            new WatchListHostRow("bank.in", AssetKind.Subdomain, "www.bank.in", AssetState.Active, ["9.9.9.9"], Seen, Seen),
            new WatchListHostRow("bank.in", AssetKind.Subdomain, "dns.bank.in", AssetState.New, ["8.8.8.8"], Seen, Seen),
            new WatchListHostRow("bank.in", AssetKind.Subdomain, "old.bank.in", AssetState.Inactive, ["1.1.1.1"], Seen, Seen),
        ]);
        _queries.Locations["9.9.9.9"] = new WatchListLocation("AS19281", "Quad9", "Switzerland", "Zurich");
        _queries.Alerts.AddRange(
        [
            new WatchListAlertRow(Guid.NewGuid(), FindingSeverity.Critical, _domain.Id, "bank.in", AssetKind.Subdomain, "www.bank.in"),
            new WatchListAlertRow(Guid.NewGuid(), FindingSeverity.Low, null, "8.8.8.8", AssetKind.IpAddress, "8.8.8.8"),
            new WatchListAlertRow(Guid.NewGuid(), FindingSeverity.High, null, "other.in", AssetKind.Domain, "other.in"), // not watched
        ]);
    }

    private static WorkspaceContext Context(Guid? organization) => new(new TestUser(Guid.NewGuid()), new TestOrganization(organization));

    private static WorkspaceContext Org => Context(Guid.NewGuid());

    [Fact]
    public async Task EveryHandler_NeedsAnOrganisation()
    {
        var none = Context(null);
        await Should.ThrowAsync<ForbiddenException>(() => new GetWatchListSummaryHandler(none, _queries, new StubClock(Seen)).HandleAsync(default));
        await Should.ThrowAsync<ForbiddenException>(() => new ListWatchListSubdomainsHandler(none, _queries).HandleAsync(_domain.Id, new WatchListSubdomainQuery(), default));
        await Should.ThrowAsync<ForbiddenException>(() => new ListWatchListAddressesHandler(none, _queries).HandleAsync(_domain.Id, new WatchListAddressQuery(), default));
        await Should.ThrowAsync<ForbiddenException>(() => new ExportWatchListHandler(none, _queries, Exporter()).HandleAsync(new WatchListExportQuery(), default));
    }

    [Fact]
    public async Task UnknownOrOtherOrganisationsIdentifiers_AreNotFound()
    {
        var id = Guid.NewGuid();
        await Should.ThrowAsync<NotFoundException>(() => new ListWatchListSubdomainsHandler(Org, _queries).HandleAsync(id, new WatchListSubdomainQuery(), default));
        await Should.ThrowAsync<NotFoundException>(() => new ListWatchListAddressesHandler(Org, _queries).HandleAsync(id, new WatchListAddressQuery(), default));
    }

    [Fact]
    public async Task Summary_CountsLiveAndInactiveSubdomains_AndAddresses()
    {
        var summary = await new GetWatchListSummaryHandler(Org, _queries, new StubClock(Seen)).HandleAsync(default);
        (summary.Identifiers, summary.Verified, summary.Subdomains, summary.NewSubdomains, summary.InactiveSubdomains, summary.Addresses).ShouldBe((2, 2, 2, 1, 1, 2));
        summary.Groups[WatchListGroups.Domains].ShouldBe(1);
        summary.Groups[WatchListGroups.IpAddresses].ShouldBe(1);
        summary.OpenAlerts.ShouldBe(new WatchListAlertCounts(1, 0, 0, 1));
        summary.Networks.ShouldHaveSingleItem().ShouldBe(new WatchListCount("Quad9", 1));
        summary.Countries.ShouldHaveSingleItem().Name.ShouldBe("Switzerland");
        summary.Discovery.Count.ShouldBe(WatchListInsights.TrendDays);
        summary.Discovery[^1].Subdomains.ShouldBe(3); // all three first seen on 15 Dec (India time)
        summary.LastScanAt.ShouldBe(Seen);
        summary.SubdomainsListed.ShouldBe(3); // www, dns and the inactive old
    }

    [Fact]
    public async Task Subdomains_OfAnAddressIdentifier_AreEmpty()
    {
        var result = await new ListWatchListSubdomainsHandler(Org, _queries).HandleAsync(_address.Id, new WatchListSubdomainQuery(), default);
        result.TotalCount.ShouldBe(0);

        var ofDomain = await new ListWatchListSubdomainsHandler(Org, _queries).HandleAsync(_domain.Id, new WatchListSubdomainQuery(), default);
        ofDomain.Items.Select(s => s.Name).ShouldBe(new[] { "www.bank.in", "dns.bank.in", "old.bank.in" }, ignoreOrder: true);
    }

    [Fact]
    public async Task Addresses_PageWithLocations_AndRejectUnknownSort()
    {
        var handler = new ListWatchListAddressesHandler(Org, _queries);
        var page = await handler.HandleAsync(_domain.Id, new WatchListAddressQuery { PageSize = 1 }, default);

        page.TotalCount.ShouldBe(2); // old.bank.in is inactive: its address is not listed
        var first = page.Items.ShouldHaveSingleItem();
        first.Ip.ShouldBe("8.8.8.8");
        first.Hosts.ShouldBe(new[] { "dns.bank.in" });

        var second = await handler.HandleAsync(_domain.Id, new WatchListAddressQuery { Page = 2, PageSize = 1 }, default);
        second.Items.ShouldHaveSingleItem().Network.ShouldBe("Quad9");

        await Should.ThrowAsync<ValidationException>(() => handler.HandleAsync(_domain.Id, new WatchListAddressQuery { Sort = "passwordHash" }, default));
    }

    [Fact]
    public async Task AddressIdentifier_ShowsTheHostsOnIt()
    {
        var page = await new ListWatchListAddressesHandler(Org, _queries).HandleAsync(_address.Id, new WatchListAddressQuery(), default);
        var row = page.Items.ShouldHaveSingleItem();
        row.Ip.ShouldBe("8.8.8.8");
        row.Hosts.ShouldBe(new[] { "dns.bank.in" });
    }

    [Fact]
    public async Task Export_Subdomains_AsCsv_IncludesInactive_WithState()
    {
        var file = await new ExportWatchListHandler(Org, _queries, Exporter())
            .HandleAsync(new WatchListExportQuery { View = WatchListExportView.Subdomains }, default);

        file.FileName.ShouldBe("assetscope-subdomains-bank-of-test-20261215.csv");
        file.ContentType.ShouldStartWith("text/csv");
        var text = Encoding.UTF8.GetString(file.Content[3..]);
        text.ShouldStartWith("\"Subdomain\",\"Identifier\",\"State\",\"IP addresses\",\"First seen (IST)\",\"Last seen (IST)\"\r\n");
        text.ShouldContain("\"dns.bank.in\",\"bank.in\",\"New\",\"8.8.8.8\",\"15 Dec 2026, 1:30 AM IST\"");
        text.ShouldContain("\"old.bank.in\",\"bank.in\",\"Inactive\"");
    }

    [Fact]
    public async Task Export_Addresses_AndIdentifiers_AsPdfAndCsv()
    {
        var handler = new ExportWatchListHandler(Org, _queries, Exporter());
        var pdf = await handler.HandleAsync(new WatchListExportQuery { View = WatchListExportView.Addresses, Format = ReportFormat.Pdf }, default);
        pdf.FileName.ShouldBe("assetscope-addresses-bank-of-test-20261215.pdf");
        pdf.ContentType.ShouldBe("application/pdf");

        _queries.Identifiers.Add(new WatchListItemDto(_domain.Id, "domain", "Domain", "=bank.in", VerificationStatus.Verified, Seen, Seen, null, 2, 2));
        var csv = await handler.HandleAsync(new WatchListExportQuery(), default);
        var text = Encoding.UTF8.GetString(csv.Content[3..]);
        text.ShouldContain("\"Domain\",\"'=bank.in\",\"Verified\",\"2\",\"2\",\"15 Dec 2026, 1:30 AM IST\",\"Not scanned yet\"");
    }

    [Fact]
    public void ExportQuery_RejectsUnknownViewsAndFormats()
    {
        var validator = new WatchListExportQueryValidator();
        validator.Validate(new WatchListExportQuery { View = (WatchListExportView)9 }).IsValid.ShouldBeFalse();
        validator.Validate(new WatchListExportQuery { Format = (ReportFormat)9 }).IsValid.ShouldBeFalse();
        validator.Validate(new WatchListExportQuery { Group = "passwords" }).IsValid.ShouldBeFalse();
        validator.Validate(new WatchListExportQuery { Group = WatchListGroups.AppUrls }).IsValid.ShouldBeTrue();
        validator.Validate(new WatchListExportQuery { View = WatchListExportView.Addresses, Format = ReportFormat.Pdf }).IsValid.ShouldBeTrue();
    }

    private static ReportExporter Exporter() => new(new StubPdf(), new StubClock(Seen));

    private sealed class StubPdf : IPdfReportRenderer
    {
        public byte[] Render(ReportTable table, DateTimeOffset generatedAt) => "%PDF-1.7"u8.ToArray();
    }

    private sealed class StubClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }
}