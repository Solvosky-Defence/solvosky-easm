using System.Text;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;

namespace SolvoSky.Easm.UnitTests.Scanning;

/// <summary>Finding rules (plan "Data model → Rules"), scan job states, table columns and the CSV export.</summary>
public sealed class FindingLifecycleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 6, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 1);
    private static readonly Guid UserId = Guid.NewGuid();

    private static Finding NewFinding() => Finding.Open(
        Guid.NewGuid(),
        "AS-SD-2026-0001",
        "assetscope",
        "subdomain-mapper",
        "subdomain",
        Guid.NewGuid(),
        new string('a', Finding.FingerprintLength),
        "shop.example.com",
        "No HTTPS redirect",
        FindingSeverity.Medium,
        Now);

    [Fact]
    public void ReScan_UpdatesTheSameFinding_AndRecordsASeverityChange()
    {
        var finding = NewFinding();

        var changes = finding.Observe("shop.example.com", null, FindingSeverity.Low, Now.AddDays(1));

        changes.Single().Kind.ShouldBe(FindingEventKind.SeverityChanged);
        finding.Severity.ShouldBe(FindingSeverity.Low);
        finding.LastSeenAt.ShouldBe(Now.AddDays(1));
        finding.FirstSeenAt.ShouldBe(Now);
    }

    [Fact]
    public void NotSeenInTwoScansInARow_IsAutoResolved_AndReopenedWhenSeenAgain()
    {
        var finding = NewFinding();

        finding.ObserveMissing(Now.AddDays(1)).ShouldBeNull();
        finding.Status.ShouldBe(FindingStatus.Open);

        finding.ObserveMissing(Now.AddDays(2))!.Kind.ShouldBe(FindingEventKind.AutoResolved);
        finding.Status.ShouldBe(FindingStatus.Fixed);
        finding.AutoResolvedAt.ShouldBe(Now.AddDays(2));

        var changes = finding.Observe("shop.example.com", "No HTTPS redirect", FindingSeverity.Medium, Now.AddDays(3));
        changes.Single().Kind.ShouldBe(FindingEventKind.Reopened);
        finding.Status.ShouldBe(FindingStatus.Open);
        finding.AutoResolvedAt.ShouldBeNull();
    }

    [Fact]
    public void SeenAgain_ResetsTheMissCounter()
    {
        var finding = NewFinding();
        finding.ObserveMissing(Now.AddDays(1));
        finding.Observe("shop.example.com", "No HTTPS redirect", FindingSeverity.Medium, Now.AddDays(2));

        finding.ObserveMissing(Now.AddDays(3)).ShouldBeNull();
        finding.Status.ShouldBe(FindingStatus.Open);
    }

    [Theory]
    [InlineData(FindingStatus.AcceptedRisk)]
    [InlineData(FindingStatus.FalsePositive)]
    public void DecisionsOfAPerson_AreKeptAcrossScans(FindingStatus decision)
    {
        var finding = NewFinding();
        finding.ChangeStatus(decision, UserId, Now).ShouldBeTrue();

        finding.Observe("shop.example.com", "No HTTPS redirect", FindingSeverity.High, Now.AddDays(1));
        finding.ObserveMissing(Now.AddDays(2));
        finding.ObserveMissing(Now.AddDays(3));

        finding.Status.ShouldBe(decision);
        finding.StatusChangedBy.ShouldBe(UserId);
    }

    [Fact]
    public void SameStatusAgain_IsNotAChange()
    {
        NewFinding().ChangeStatus(FindingStatus.Open, UserId, Now).ShouldBeFalse();
    }

    [Fact]
    public void FindingEvents_KeepPlainText_WithinTheLimit()
    {
        var finding = NewFinding();
        var comment = FindingEvent.For(finding, FindingEventKind.Comment, UserId, null, null, "  <b>checked</b> " + new string('x', 3000));

        comment.Text!.Length.ShouldBe(FindingEvent.TextMaxLength);
        comment.Text.ShouldStartWith("<b>checked</b>"); // stored as text; the UI renders it as text
        comment.OrganizationId.ShouldBe(finding.OrganizationId);
    }

    // ── Scan jobs ───────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void ScanJob_RetriesTwice_ThenFails()
    {
        var job = ScanJob.Queue(Guid.NewGuid(), "assetscope", null, ScanTrigger.Manual, UserId, null, Now);

        for (var attempt = 1; attempt <= ScanJob.MaxAttempts; attempt++)
        {
            SetAttempts(job, attempt);
            job.Fail("scanner_error", Now);
        }

        job.Status.ShouldBe(ScanStatus.Failed);
        job.IsFinished.ShouldBeTrue();
        job.ErrorCode.ShouldBe("scanner_error");
    }

    [Fact]
    public void ScanJob_QueuedIsCancelledAtOnce_FinishedCannotBeCancelled()
    {
        var job = ScanJob.Queue(Guid.NewGuid(), "assetscope", null, ScanTrigger.Auto, null, null, Now);
        job.RequestCancel(Now).ShouldBeTrue();
        job.Status.ShouldBe(ScanStatus.Cancelled);
        job.RequestCancel(Now).ShouldBeFalse();

        var skipped = ScanJob.Skipped(Guid.NewGuid(), "assetscope", null, ScanTrigger.Manual, UserId, null, "no_verified_identifiers", Now);
        skipped.IsFinished.ShouldBeTrue();
        skipped.ErrorCode.ShouldBe("no_verified_identifiers");
    }

    private static void SetAttempts(ScanJob job, int attempts) =>
        typeof(ScanJob).GetProperty(nameof(ScanJob.Attempts))!.SetValue(job, attempts);

    // ── Table columns and export ─────────────────────────────────────────────────────────────────────

    private static FindingRawRow Row(string subModule, DateTimeOffset? expiresAt = null, bool? privacy = null, IReadOnlyList<string>? addresses = null) => new(
        Guid.NewGuid(),
        "AS-SD-2026-0001",
        "assetscope",
        subModule,
        FindingSeverity.Medium,
        FindingStatus.AcceptedRisk,
        "shop.example.com",
        "No HTTPS redirect",
        Now,
        Now,
        2,
        "shop.example.com",
        AssetState.New,
        addresses ?? ["203.0.113.10", "203.0.113.11"],
        "Example Registrar",
        Now.AddYears(-2),
        expiresAt,
        privacy);

    [Fact]
    public void SubdomainRows_HaveTheTableColumns()
    {
        var data = FindingColumns.Data(Row("subdomain-mapper"), Today);

        data["subdomain"].ShouldBe("shop.example.com");
        data["note"].ShouldBe("No HTTPS redirect");
        data["ip"].ShouldBe("203.0.113.10");
        data["state"].ShouldBe("New");
        data["detected"].ShouldBe("2026-12-01");
        FindingColumns.Data(Row("subdomain-mapper", addresses: []), Today)["ip"].ShouldBe("—");

        var withParent = FindingColumns.Data(Row("subdomain-mapper") with { RootDomain = "example.com", TlsIssuer = "DigiCert Inc" }, Today);
        withParent["parentDomain"].ShouldBe("example.com");
        withParent["issuedBy"].ShouldBe("DigiCert Inc");
        data["issuedBy"].ShouldBe("—"); // no certificate seen yet
    }

    [Fact]
    public void WhoisRows_HaveTheTableColumns()
    {
        // 18:29 UTC on 20 Dec = 23:59 IST on 20 Dec → 19 days left in India dates.
        var data = FindingColumns.Data(Row("whois-watchguard", new DateTimeOffset(2026, 12, 20, 18, 29, 0, TimeSpan.Zero), false), Today);

        data["domain"].ShouldBe("shop.example.com");
        data["remainingDays"].ShouldBe(19);
        data["expiryBand"].ShouldBe("Critical (<30d)");
        data["privacy"].ShouldBe("Disabled");
        data["registrar"].ShouldBe("Example Registrar");
        data["registeredAt"].ShouldBe("2024-12-01");
        data["expiresAt"].ShouldBe("2026-12-20");
        data["location"].ShouldBe("—"); // not located yet
        data["detected"].ShouldBe("2026-12-01"); // first found by us, not the registration date
    }

    [Theory]
    [InlineData(null, ExpiryBand.Unknown)]
    [InlineData(-5, ExpiryBand.Critical)]
    [InlineData(29, ExpiryBand.Critical)]
    [InlineData(30, ExpiryBand.Warning)]
    [InlineData(59, ExpiryBand.Warning)]
    [InlineData(60, ExpiryBand.Healthy)]
    public void Bands(int? days, ExpiryBand band) => FindingColumns.Band(days).ShouldBe(band);

    [Fact]
    public void RemainingDays_UseIndiaDates()
    {
        // 19:00 UTC on 1 Dec is already 2 Dec in India.
        FindingColumns.RemainingDays(new DateTimeOffset(2026, 12, 1, 19, 0, 0, TimeSpan.Zero), Today).ShouldBe(1);
        FindingColumns.DayStart(Today, 30).ShouldBe(new DateTimeOffset(2026, 12, 30, 18, 30, 0, TimeSpan.Zero));
        FindingColumns.DayStart(Today, 0).Offset.ShouldBe(TimeSpan.Zero);
        IstCalendar.Offset.ShouldBe(TimeSpan.FromHours(5.5));
    }

    [Theory]
    [InlineData("=HYPERLINK(\"http://x\")", "\"'=HYPERLINK(\"\"http://x\"\")\"")]
    [InlineData("+1", "\"'+1\"")]
    [InlineData("-2", "\"'-2\"")]
    [InlineData("@SUM(A1)", "\"'@SUM(A1)\"")]
    [InlineData("shop.example.com", "\"shop.example.com\"")]
    [InlineData(null, "\"\"")]
    public void CsvCells_CannotRunFormulas(string? value, string expected) =>
        ExportFindingsHandler.Cell(value).ShouldBe(expected);

    [Theory]
    [InlineData("AS-SD", 2026, 12, 1, "AS-SD-2612-0001")]
    [InlineData("AS-WH", 2027, 1, 42, "AS-WH-2701-0042")]
    [InlineData("AS-SD", 2030, 9, 12345, "AS-SD-3009-12345")]
    public void AlertIds_HavePrefix_YearAndMonth_AndNumber(string prefix, int year, int month, long number, string expected) =>
        SolvoSky.Easm.Infrastructure.Scanning.FindingWriter.FormatReference(prefix, new DateOnly(year, month, 1), number).ShouldBe(expected);

    [Fact]
    public void StatusLabels_MatchTheTable()
    {
        FindingColumns.StatusLabel(FindingStatus.AcceptedRisk).ShouldBe("Accept Risk");
        FindingColumns.StatusLabel(FindingStatus.FalsePositive).ShouldBe("False Positive");
        FindingColumns.StatusLabel(FindingStatus.Open).ShouldBe("Open");
        Encoding.UTF8.GetByteCount(FindingColumns.IstDate(Now)).ShouldBe(10);
    }
}