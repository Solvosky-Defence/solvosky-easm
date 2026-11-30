using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Operations;
using SolvoSky.Easm.Domain.Scope;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.UnitTests.Admin;

public sealed class SubscriptionRulesTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    private static Organization NewOrganization(SubscriptionTerm term = SubscriptionTerm.OneYear, decimal amount = 1000) =>
        Organization.Create(
            "ORG-2026-01",
            "Acme Technologies",
            Today,
            PlanDefaults.For(PlanTier.Professional),
            new SubscriptionTerms(PlanTier.Professional, term, Today, SubscriptionTerms.EndFor(Today, term), amount),
            ["SurfaceWatch", "assetscope", "assetscope"]);

    [Fact]
    public void EndDates_FollowTheDuration()
    {
        SubscriptionTerms.EndFor(Today, SubscriptionTerm.Trial).ShouldBe(Today.AddDays(15));
        SubscriptionTerms.EndFor(Today, SubscriptionTerm.OneYear).ShouldBe(new DateOnly(2027, 11, 30));
        SubscriptionTerms.EndFor(Today, SubscriptionTerm.ThreeYears).ShouldBe(new DateOnly(2029, 11, 30));
        SubscriptionTerms.EndFor(new DateOnly(2028, 2, 29), SubscriptionTerm.OneYear).ShouldBe(new DateOnly(2029, 2, 28));
    }

    [Theory]
    [InlineData(SubscriptionTerm.Trial, 0, true)]
    [InlineData(SubscriptionTerm.Trial, 1, false)]
    [InlineData(SubscriptionTerm.OneYear, -1, false)]
    [InlineData(SubscriptionTerm.OneYear, 0.001, false)]
    [InlineData(SubscriptionTerm.OneYear, 450000.5, true)]
    public void Terms_ValidateAmounts(SubscriptionTerm term, double amount, bool valid)
    {
        var terms = new SubscriptionTerms(PlanTier.Starter, term, Today, SubscriptionTerms.EndFor(Today, term), (decimal)amount);
        (terms.Problem() is null).ShouldBe(valid);
    }

    [Fact]
    public void Terms_RejectDatesThatDoNotMatchTheDuration()
    {
        new SubscriptionTerms(PlanTier.Starter, SubscriptionTerm.OneYear, Today, Today.AddDays(30), 0).Problem().ShouldNotBeNull();
        new SubscriptionTerms(PlanTier.Starter, SubscriptionTerm.Custom, Today, Today.AddDays(30), 0).Problem().ShouldBeNull();
        new SubscriptionTerms(PlanTier.Starter, SubscriptionTerm.Custom, Today, Today, 0).Problem().ShouldNotBeNull();
    }

    [Fact]
    public void Create_NormalisesModulesAndStartsActive()
    {
        var organization = NewOrganization();

        organization.Modules.ShouldBe(new[] { "assetscope", "surfacewatch" });
        organization.SubscriptionStatus.ShouldBe(SubscriptionStatus.Active);
        organization.DisplayStatus(Today).ShouldBe("Active");
        organization.CanScan(Today).ShouldBeTrue();
        NewOrganization(SubscriptionTerm.Trial, 0).SubscriptionStatus.ShouldBe(SubscriptionStatus.Trial);
    }

    [Fact]
    public void Status_BecomesExpiredAfterTheEndDate_AndScanningStops()
    {
        var organization = NewOrganization();
        var afterEnd = organization.EndsOn.AddDays(1);

        organization.DisplayStatus(organization.EndsOn).ShouldBe("Active");
        organization.DisplayStatus(afterEnd).ShouldBe("Expired");
        organization.CanScan(afterEnd).ShouldBeFalse();
    }

    [Fact]
    public void PauseAndResume_RestoreThePreviousStatus()
    {
        var organization = NewOrganization(SubscriptionTerm.Trial, 0);

        organization.PauseSubscription();
        organization.SubscriptionStatus.ShouldBe(SubscriptionStatus.Paused);
        organization.CanScan(Today).ShouldBeFalse();

        organization.ResumeSubscription();
        organization.SubscriptionStatus.ShouldBe(SubscriptionStatus.Trial);
    }

    [Fact]
    public void SuspensionAndScanningSwitch_BlockScans()
    {
        var organization = NewOrganization();
        organization.SetScanning(false);
        organization.CanScan(Today).ShouldBeFalse();

        organization.SetScanning(true);
        organization.Suspend(DateTimeOffset.UtcNow);
        organization.DisplayStatus(Today).ShouldBe("Suspended");
        organization.CanScan(Today).ShouldBeFalse();
    }

    [Fact]
    public void Renew_MustExtendTheEndDate_AndContinuesTheRunningPeriod()
    {
        var organization = NewOrganization();
        var shorter = new SubscriptionTerms(PlanTier.Professional, SubscriptionTerm.Custom, Today, organization.EndsOn, 0);
        Should.Throw<InvalidOperationException>(() => organization.Renew(shorter, Today));

        var next = organization.EndsOn;
        organization.Renew(new SubscriptionTerms(PlanTier.Enterprise, SubscriptionTerm.OneYear, next, SubscriptionTerms.EndFor(next, SubscriptionTerm.OneYear), 9000), Today);

        organization.StartsOn.ShouldBe(Today);
        organization.EndsOn.ShouldBe(next.AddYears(1));
        organization.Plan.ShouldBe(PlanTier.Enterprise);
        organization.CanScan(Today).ShouldBeTrue();
    }

    [Fact]
    public void Allowances_CannotGoBelowUsage()
    {
        var organization = NewOrganization();

        Should.Throw<InvalidOperationException>(() => organization.SetAllowances(new Allowances(1, 2, 10), orgAdminsUsed: 1, analystsUsed: 3, identifiersUsed: 0));
        organization.SetAllowances(new Allowances(2, 30, 200), 1, 3, 10).ShouldBeTrue();
        organization.SetAllowances(new Allowances(2, 30, 200), 1, 3, 10).ShouldBeFalse();
        new Allowances(0, 1, 1).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void History_SnapshotsTheCurrentState()
    {
        var organization = NewOrganization();
        var snapshot = SubscriptionEvent.Snapshot(organization, SubscriptionAction.Created, DateTimeOffset.UtcNow);

        snapshot.OrganizationId.ShouldBe(organization.Id);
        snapshot.Modules.ShouldBe(organization.Modules);
        snapshot.IdentifierAllowance.ShouldBe(100);
    }
}

public sealed class IdentifierRulesTests
{
    [Theory]
    [InlineData("domain", "Example.COM", "example.com")]
    [InlineData("public-ip", "8.8.8.8", "8.8.8.8")]
    [InlineData("https-url:apps.apple.com", "https://apps.apple.com/app/id123", "https://apps.apple.com/app/id123")]
    [InlineData("https-url", "https://www.linkedin.com/company/example", "https://www.linkedin.com/company/example")]
    [InlineData("email", "CEO@Example.com", "ceo@example.com")]
    [InlineData("keyword", "  Acme Pay ", "Acme Pay")]
    [InlineData("bin", "45678901", "45678901")]
    public void ValidValues_AreNormalised(string rule, string input, string expected)
    {
        IdentifierRules.TryNormalize(rule, input, out var normalized, out var error).ShouldBeTrue(error);
        normalized.ShouldBe(expected);
    }

    [Theory]
    [InlineData("domain", "https://example.com/path")]
    [InlineData("public-ip", "10.0.0.1")]
    [InlineData("public-ip", "192.0.2.10")]
    [InlineData("https-url:apps.apple.com", "https://apps.apple.com.evil.example/app")]
    [InlineData("https-url:play.google.com", "http://play.google.com/store")]
    [InlineData("https-url", "https://user:pass@example.com/")]
    [InlineData("email", "not-an-email")]
    [InlineData("keyword", "a")]
    [InlineData("bin", "1234567")]
    [InlineData("unknown-rule", "anything")]
    [InlineData("domain", "")]
    public void InvalidValues_AreRejected(string rule, string input)
    {
        IdentifierRules.TryNormalize(rule, input, out _, out var error).ShouldBeFalse();
        error.ShouldNotBeNullOrWhiteSpace();
    }
}

public sealed class AdminEntityTests
{
    [Fact]
    public void Identifier_RejectNeedsAReason()
    {
        var identifier = Identifier.Submit(Guid.NewGuid(), "domain", "example.com");
        Should.Throw<ArgumentException>(() => identifier.Reject(Guid.NewGuid(), DateTimeOffset.UtcNow, "  "));

        identifier.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow, "PoA ref 42");
        identifier.Status.ShouldBe(VerificationStatus.Verified);
        identifier.ReviewNote.ShouldBe("PoA ref 42");
    }

    [Fact]
    public void Takedown_ResolvedStatusesSetTheResolvedTime()
    {
        var today = new DateOnly(2026, 11, 30);
        var takedown = Takedown.File(Guid.NewGuid(), "TKD-2026-001", "Phishing site", "Look-alike domain", "https://login-acme.example.net", TakedownPriority.High, today, today.AddDays(3));

        takedown.ChangeStatus(TakedownStatus.InReview, null, DateTimeOffset.UtcNow);
        takedown.ResolvedAt.ShouldBeNull();
        takedown.ChangeStatus(TakedownStatus.TakenDown, "Removed", DateTimeOffset.UtcNow);
        takedown.ResolvedAt.ShouldNotBeNull();
        takedown.LatestNote.ShouldBe("Removed");
    }

    [Fact]
    public void AuditEntry_StripsControlCharactersAndLimitsLength()
    {
        var entry = AuditEntry.Record(DateTimeOffset.UtcNow, null, null, "test", "line one\nline two" + new string('x', 600));
        entry.Summary.ShouldNotContain("\n");
        entry.Summary.Length.ShouldBe(AuditEntry.SummaryMaxLength);
    }
}