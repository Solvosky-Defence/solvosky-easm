using System.Globalization;

using FluentValidation;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Application.Notifications;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Notifications;
using SolvoSky.Easm.Domain.Operations;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Domain.Scope;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.UnitTests.Admin;

/// <summary>
/// Business rules of every CPanel use case, run against an in-memory store (no database): conflicts, allowances,
/// subscription rules, scanning rules, invitations and the audit trail.
/// </summary>
public sealed class AdminHandlerTests
{
    // 06:30 UTC = 12:00 IST on 30 Nov 2026.
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 6, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 11, 30);
    private static readonly Guid AdminId = Guid.NewGuid();

    private readonly FakeAdminStore _store = new();
    private readonly AdminContext _context;
    private readonly UserInvitations _invitations;
    private readonly FakeEmailOutbox _outbox = new();
    private readonly FakeScanQueue _queue = new();
    private readonly IdentifierOnboarding _onboarding;

    public AdminHandlerTests()
    {
        _context = new AdminContext(new FakeCurrentUser(AdminId), new FixedClock(Now), _store);
        _invitations = new UserInvitations(_store, new FakeHasher(), new FakeSettings(), _context, _outbox);
        _onboarding = new IdentifierOnboarding(_store, _context, _queue);
    }

    private Organization AddOrganization(string name = "Acme", Allowances? allowances = null, SubscriptionTerm term = SubscriptionTerm.OneYear)
    {
        var organization = Organization.Create(
            $"ORG-2026-{_store.Organizations.Count + 1:00}",
            name,
            Today,
            allowances ?? new Allowances(1, 1, 3),
            new SubscriptionTerms(PlanTier.Starter, term, Today, SubscriptionTerms.EndFor(Today, term), term == SubscriptionTerm.Trial ? 0 : 100),
            ["assetscope"]);
        _store.Organizations.Add(organization);
        return organization;
    }

    private static CreateOrganizationRequest NewRequest(string name = "Northstar") => new(
        name,
        PlanTier.Professional,
        null,
        SubscriptionTerm.Trial,
        Today,
        null,
        0,
        ["assetscope"],
        [new IdentifierInput("domain", "Northstar.Example.com"), new IdentifierInput("keyword", "Northstar Pay")],
        new FirstAdminInput("Priya Mehta", "Priya@Example.com"));

    // ── Organisations ─────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateOrganization_StoresOrganisationHistoryIdentifiersAdminAndAudit()
    {
        var result = await new CreateOrganizationHandler(_store, _context, _invitations, _onboarding).HandleAsync(NewRequest(), default);

        var organization = _store.Organizations.Single();
        organization.Reference.ShouldBe(result.Reference);
        organization.SubscriptionStatus.ShouldBe(SubscriptionStatus.Trial);
        organization.Allowances.ShouldBe(PlanDefaults.For(PlanTier.Professional)); // defaults when none given
        organization.EndsOn.ShouldBe(Today.AddDays(SubscriptionTerms.TrialDays));

        _store.Identifiers.Select(i => i.Value).ShouldBe(new[] { "northstar.example.com", "Northstar Pay" });
        // Verified automatically (the Super Admin who added them is the reviewer) and scanned at once.
        _store.Identifiers.ShouldAllBe(i => i.Status == VerificationStatus.Verified && i.OrganizationId == organization.Id
            && i.ReviewedBy == AdminId && i.ReviewNote == IdentifierOnboarding.AutoVerifiedNote);
        var domain = _store.Identifiers.Single(i => i.TypeCode == "domain");
        _queue.Requests.Single().ShouldBe(new ScanRequest(organization.Id, "assetscope", null, ScanTrigger.Onboarding, AdminId, domain.Id));
        _store.Audit.Single(a => a.Action == "organization.created").Summary.ShouldContain("2 verified automatically");
        _store.Events.Single().Action.ShouldBe(SubscriptionAction.Created);

        var admin = _store.Users.Single();
        admin.Email.ShouldBe("priya@example.com");
        admin.Role.ShouldBe(UserRole.OrgAdmin);
        admin.Status.ShouldBe(UserStatus.PendingInvitation);
        var temporaryPassword = result.FirstAdmin.ShouldNotBeNull().TemporaryPassword.ShouldNotBeNull();
        admin.InvitationPasswordHash.ShouldBe($"hash:{temporaryPassword}"); // only the hash is stored

        _store.Audit.Select(a => a.Action).ShouldBe(new[] { "organization.created", "user.invited" });
        _store.Audit.ShouldAllBe(a => a.ActorUserId == AdminId);
        _store.Audit.ShouldNotContain(a => a.Summary.Contains(temporaryPassword, StringComparison.Ordinal)); // never logged
        _store.Saves.ShouldBe(1); // one transaction
    }

    [Fact]
    public async Task CreateOrganization_RejectsDuplicateNamesUnknownModulesAndBadIdentifiers()
    {
        AddOrganization("Northstar");
        var handler = new CreateOrganizationHandler(_store, _context, _invitations, _onboarding);

        (await Should.ThrowAsync<ConflictException>(() => handler.HandleAsync(NewRequest("NORTHSTAR"), default))).Code.ShouldBe("organization_name_taken");
        (await Should.ThrowAsync<BusinessRuleException>(() => handler.HandleAsync(NewRequest("Other") with { Modules = ["no-such-module"] }, default)))
            .Code.ShouldBe("invalid_module");
        await Should.ThrowAsync<ValidationException>(() =>
            handler.HandleAsync(NewRequest("Other") with { Identifiers = [new IdentifierInput("ip-address", "192.168.1.1")] }, default));
        await Should.ThrowAsync<ValidationException>(() =>
            handler.HandleAsync(NewRequest("Other") with { Identifiers = [new IdentifierInput("unknown-type", "x")] }, default));
        (await Should.ThrowAsync<BusinessRuleException>(() => handler.HandleAsync(NewRequest("Other") with { Amount = 5 }, default)))
            .Code.ShouldBe("invalid_subscription"); // trials are free

        _store.Saves.ShouldBe(0);
    }

    [Fact]
    public async Task CreateOrganization_EnforcesTheIdentifierAllowance()
    {
        var request = NewRequest() with { Allowances = new AllowancesDto(1, 1, 1) };
        (await Should.ThrowAsync<BusinessRuleException>(() => new CreateOrganizationHandler(_store, _context, _invitations, _onboarding).HandleAsync(request, default)))
            .Code.ShouldBe("identifier_allowance_reached");
    }

    [Fact]
    public async Task UpdateOrganization_CannotLowerAllowancesBelowUsage_AndRecordsHistory()
    {
        var organization = AddOrganization();
        _store.Identifiers.Add(Identifier.Submit(organization.Id, "domain", "a.example.com"));
        _store.Identifiers.Add(Identifier.Submit(organization.Id, "domain", "b.example.com"));
        var handler = new UpdateOrganizationHandler(_store, _context);

        var tooLow = new UpdateOrganizationRequest("Acme", Today, ["assetscope"], new AllowancesDto(1, 1, 1));
        (await Should.ThrowAsync<BusinessRuleException>(() => handler.HandleAsync(organization.Id, tooLow, default))).Code.ShouldBe("allowance_below_usage");

        await handler.HandleAsync(organization.Id, new UpdateOrganizationRequest("Acme Ltd", Today, ["assetscope", "surfacewatch"], new AllowancesDto(2, 5, 10)), default);

        organization.Name.ShouldBe("Acme Ltd");
        organization.Modules.ShouldBe(new[] { "assetscope", "surfacewatch" });
        _store.Events.Select(e => e.Action).ShouldBe(new[] { SubscriptionAction.ModulesChanged, SubscriptionAction.AllowancesChanged });
        _store.Audit.Last().Summary.ShouldContain("renamed from Acme");
    }

    [Fact]
    public async Task UpdateOrganization_RejectsFutureOnboardingDates()
    {
        var organization = AddOrganization();
        var request = new UpdateOrganizationRequest("Acme", Today.AddDays(1), ["assetscope"], new AllowancesDto(1, 1, 3));
        (await Should.ThrowAsync<BusinessRuleException>(() => new UpdateOrganizationHandler(_store, _context).HandleAsync(organization.Id, request, default)))
            .Code.ShouldBe("invalid_date");
    }

    [Fact]
    public async Task UnknownOrganisation_IsNotFound()
    {
        await Should.ThrowAsync<NotFoundException>(() => new SetScanningHandler(_store, _context).HandleAsync(Guid.NewGuid(), false, default));
        await Should.ThrowAsync<NotFoundException>(() => new DeleteOrganizationHandler(_store, _context).HandleAsync(Guid.NewGuid(), withResults: false, default));
    }

    [Fact]
    public async Task DeleteOrganization_DisablesItsUsersAndSoftDeletes()
    {
        var organization = AddOrganization();
        var user = User.InviteOrganizationUser(EmailAddress.Create("a@example.com"), "A", UserRole.OrgAdmin, organization.Id);
        _store.Users.Add(user);

        await new DeleteOrganizationHandler(_store, _context).HandleAsync(organization.Id, withResults: false, default);

        _store.Removed.ShouldContain(organization);
        _store.Purged.ShouldBeEmpty(); // its scan results are kept
        organization.Status.ShouldBe(OrganizationStatus.Suspended);
        user.Status.ShouldBe(UserStatus.Disabled);
        _store.Audit.Single().Action.ShouldBe("organization.deleted");
    }

    [Fact]
    public async Task DeleteOrganizationWithData_DeletesItsResults_DisablesUsers_AndIsRecorded()
    {
        var organization = AddOrganization();
        var user = User.InviteOrganizationUser(EmailAddress.Create("b@example.com"), "B", UserRole.Analyst, organization.Id);
        _store.Users.Add(user);

        await new DeleteOrganizationHandler(_store, _context).HandleAsync(organization.Id, withResults: true, default);

        _store.Purged.ShouldBe(new object[] { organization });
        _store.Removed.ShouldContain(organization);
        user.Status.ShouldBe(UserStatus.Disabled);
        var audit = _store.Audit.Single();
        audit.Action.ShouldBe("organization.deleted-with-data");
        audit.Summary.ShouldEndWith("(1 users disabled, 3 findings deleted)");
    }

    [Fact]
    public async Task SuspendAndReactivate_AreAudited()
    {
        var organization = AddOrganization();
        var handler = new SetOrganizationSuspendedHandler(_store, _context);

        await handler.HandleAsync(organization.Id, suspend: true, default);
        organization.IsActive.ShouldBeFalse();
        await handler.HandleAsync(organization.Id, suspend: false, default);
        organization.IsActive.ShouldBeTrue();

        _store.Audit.Select(a => a.Action).ShouldBe(new[] { "organization.suspended", "organization.reactivated" });
    }

    // ── Subscriptions & scanning ──────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Renew_MustExtend_AndCanChangeThePackage()
    {
        var organization = AddOrganization();
        var handler = new RenewSubscriptionHandler(_store, _context);

        var shorter = new RenewSubscriptionRequest(true, null, null, SubscriptionTerm.Custom, Today, organization.EndsOn, 0);
        (await Should.ThrowAsync<BusinessRuleException>(() => handler.HandleAsync(organization.Id, shorter, default))).Code.ShouldBe("invalid_renewal");

        var change = new RenewSubscriptionRequest(false, PlanTier.Enterprise, ["assetscope", "mailshield"], SubscriptionTerm.ThreeYears, organization.EndsOn, null, 900000);
        await handler.HandleAsync(organization.Id, change, default);

        organization.Plan.ShouldBe(PlanTier.Enterprise);
        organization.Modules.ShouldContain("mailshield");
        organization.EndsOn.ShouldBe(Today.AddYears(4));
        _store.Events.Single().Action.ShouldBe(SubscriptionAction.Renewed);
    }

    [Fact]
    public async Task PauseResume_RecordHistoryOnlyWhenTheStatusChanges()
    {
        var organization = AddOrganization();
        var handler = new SetSubscriptionPausedHandler(_store, _context);

        await handler.HandleAsync(organization.Id, pause: true, default);
        await handler.HandleAsync(organization.Id, pause: true, default); // no-op
        await handler.HandleAsync(organization.Id, pause: false, default);

        _store.Events.Select(e => e.Action).ShouldBe(new[] { SubscriptionAction.Paused, SubscriptionAction.Resumed });
        organization.SubscriptionStatus.ShouldBe(SubscriptionStatus.Active);
    }

    [Fact]
    public async Task ChangeSubscription_UpdatesTermsAndStatus()
    {
        var organization = AddOrganization();
        var request = new ChangeSubscriptionRequest(PlanTier.Professional, ["assetscope"], SubscriptionTerm.Custom, Today, Today.AddDays(90), 5000, SubscriptionStatus.Cancelled);

        await new ChangeSubscriptionHandler(_store, _context).HandleAsync(organization.Id, request, default);

        organization.EndsOn.ShouldBe(Today.AddDays(90));
        organization.SubscriptionStatus.ShouldBe(SubscriptionStatus.Cancelled);
        organization.CanScan(Today).ShouldBeFalse();
    }

    [Fact]
    public async Task ScanNow_RecordsTheRequest_AndQueuesAManualScan()
    {
        var organization = AddOrganization();
        var handler = new StartScanHandler(_store, _context, _queue);

        var result = await handler.HandleAsync(organization.Id, new StartScanRequest("AssetScope", "subdomain-mapper"), default);

        result.Status.ShouldBe(ScanStatus.Queued);
        result.ScanId.ShouldBe(_queue.NextId);
        _store.ScanSettings.Single().LastRequestedBy.ShouldBe(AdminId);
        var request = _queue.Requests.Single();
        request.ShouldBe(new ScanRequest(organization.Id, "assetscope", "subdomain-mapper", ScanTrigger.Manual, AdminId, null));
    }

    [Fact]
    public async Task ScanNow_RefusesModulesOutsideThePlan_AndUnknownSubModules()
    {
        var organization = AddOrganization();
        var handler = new StartScanHandler(_store, _context, _queue);

        await Should.ThrowAsync<NotFoundException>(() => handler.HandleAsync(organization.Id, new StartScanRequest("mailshield", null), default));
        await Should.ThrowAsync<NotFoundException>(() => handler.HandleAsync(organization.Id, new StartScanRequest("assetscope", "open-ports"), default));
        _queue.Requests.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(ScanSkipReasons.OrganizationCannotScan, "scanning_blocked")]
    [InlineData(ScanSkipReasons.NoVerifiedIdentifiers, ScanSkipReasons.NoVerifiedIdentifiers)]
    [InlineData(ScanSkipReasons.DailyLimit, ScanSkipReasons.DailyLimit)]
    [InlineData(ScanSkipReasons.KillSwitch, ScanSkipReasons.KillSwitch)]
    public async Task ScanNow_ReportsWhyTheQueueSkippedIt(string reason, string code)
    {
        var organization = AddOrganization();
        _queue.SkipWith = reason;

        var exception = await Should.ThrowAsync<BusinessRuleException>(
            () => new StartScanHandler(_store, _context, _queue).HandleAsync(organization.Id, new StartScanRequest("assetscope", null), default));

        exception.Code.ShouldBe(code);
        exception.Message.ShouldBe(ScanSkipMessages.For(reason));
    }

    [Fact]
    public async Task ScanMode_IsStoredPerModule()
    {
        var organization = AddOrganization();
        await new SetModuleScanModeHandler(_store, _context).HandleAsync(organization.Id, "assetscope", new SetScanModeRequest(ScanMode.Auto), default);
        _store.ScanSettings.Single().Mode.ShouldBe(ScanMode.Auto);
    }

    // ── Users ─────────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateUser_ChecksEmailUniquenessAndSeats()
    {
        var organization = AddOrganization(allowances: new Allowances(1, 1, 3));
        var handler = new CreateUserHandler(_store, _invitations, _context);

        var invitation = await handler.HandleAsync(new CreateUserRequest(organization.Id, "Analyst One", "one@example.com", UserRole.Analyst), default);
        invitation.TemporaryPassword.ShouldNotBeNull().Length.ShouldBe(TemporaryPassword.Length);
        invitation.EmailQueued.ShouldBeFalse();
        invitation.Reference.ShouldNotBeNull();

        (await Should.ThrowAsync<ConflictException>(() => handler.HandleAsync(new CreateUserRequest(organization.Id, "Again", "ONE@example.com", UserRole.OrgAdmin), default)))
            .Code.ShouldBe("email_in_use");
        (await Should.ThrowAsync<BusinessRuleException>(() => handler.HandleAsync(new CreateUserRequest(organization.Id, "Two", "two@example.com", UserRole.Analyst), default)))
            .Code.ShouldBe("seat_allowance_reached");
    }

    [Fact]
    public async Task SuspendedUsers_FreeTheirSeat_AndReactivationChecksItAgain()
    {
        var organization = AddOrganization(allowances: new Allowances(1, 1, 3));
        var create = new CreateUserHandler(_store, _invitations, _context);
        var first = await create.HandleAsync(new CreateUserRequest(organization.Id, "First", "first@example.com", UserRole.Analyst), default);
        var suspend = new SetUserSuspendedHandler(_store, _context);

        await suspend.HandleAsync(first.UserId, suspend: true, default);
        await create.HandleAsync(new CreateUserRequest(organization.Id, "Second", "second@example.com", UserRole.Analyst), default);

        (await Should.ThrowAsync<BusinessRuleException>(() => suspend.HandleAsync(first.UserId, suspend: false, default))).Code.ShouldBe("seat_allowance_reached");
    }

    [Fact]
    public async Task SeatChanges_HoldTheOrganisationLock_AndCommitOnlyWhenSaved()
    {
        // Security audit 2026-12-14 (X-2c7c4f6a25): the seat check and the new account are one locked unit.
        var organization = AddOrganization(allowances: new Allowances(1, 1, 3));
        var create = new CreateUserHandler(_store, _invitations, _context);

        await create.HandleAsync(new CreateUserRequest(organization.Id, "One", "one@example.com", UserRole.Analyst), default);
        _store.SeatLocks.ShouldBe([organization.Id]);
        _store.SeatCommits.ShouldBe(1);

        await Should.ThrowAsync<BusinessRuleException>(() =>
            create.HandleAsync(new CreateUserRequest(organization.Id, "Two", "two@example.com", UserRole.Analyst), default));
        _store.SeatLocks.Count.ShouldBe(2);
        _store.SeatCommits.ShouldBe(1); // refused: nothing committed
        _store.OpenSeatScopes.ShouldBe(0); // every lock released
    }

    [Fact]
    public async Task OrgAdminInvitations_AreLimitedPerDay_SuperAdminsAreNot()
    {
        // Security audit 2026-12-14 (X-a58b2e37a2): invite → suspend → invite cannot send unlimited e-mails.
        var organization = AddOrganization(allowances: new Allowances(1, 50, 3));
        var create = new CreateUserHandler(_store, _invitations, _context);
        _store.UsersCreatedToday = InviteAnalystHandler.MaxInvitationsPerDay;

        (await Should.ThrowAsync<BusinessRuleException>(() => create.HandleAsync(
                new CreateUserRequest(organization.Id, "Next", "next@example.com", UserRole.Analyst),
                InviteAnalystHandler.MaxInvitationsPerDay,
                default)))
            .Code.ShouldBe("invitation_limit_reached");

        // The CPanel (Super Admin) is not limited.
        await create.HandleAsync(new CreateUserRequest(organization.Id, "Next", "next@example.com", UserRole.Analyst), default);
    }

    [Fact]
    public async Task ResendInvitation_ReplacesTheTemporaryPassword_OnlyBeforeActivation()
    {
        var organization = AddOrganization();
        var first = await new CreateUserHandler(_store, _invitations, _context).HandleAsync(new CreateUserRequest(organization.Id, "First", "first@example.com", UserRole.OrgAdmin), default);
        var handler = new ResendInvitationHandler(_store, _invitations, _context, _outbox);

        var second = await handler.HandleAsync(first.UserId, default);
        second.TemporaryPassword.ShouldNotBe(first.TemporaryPassword);
        _store.Users.Single().InvitationPasswordHash.ShouldBe($"hash:{second.TemporaryPassword}");

        var user = _store.Users.Single();
        user.StartActivation();
        user.SetPassword("own-password-hash", Now);
        user.ActivateWithoutMfa();
        (await Should.ThrowAsync<BusinessRuleException>(() => handler.HandleAsync(first.UserId, default))).Code.ShouldBe("invitation_not_possible");
    }

    [Fact]
    public async Task EmailOn_InviteQueuesAnEmail_AndNeverReturnsOrStoresAPassword()
    {
        _outbox.Enabled = true;
        var organization = AddOrganization();

        var invitation = await new CreateUserHandler(_store, _invitations, _context)
            .HandleAsync(new CreateUserRequest(organization.Id, "Mail User", "mail@example.com", UserRole.Analyst), default);

        invitation.EmailQueued.ShouldBeTrue();
        invitation.TemporaryPassword.ShouldBeNull();
        invitation.ExpiresAt.ShouldBeNull();
        var user = _store.Users.Single();
        user.Status.ShouldBe(UserStatus.PendingInvitation);
        user.InvitationPasswordHash.ShouldBeNull(); // created by the sender at e-mail time
        _outbox.Queued.ShouldBe(new[] { (EmailKind.Invitation, user.Id, (Guid?)organization.Id) });
    }

    [Fact]
    public async Task EmailOn_ResendRevokesTheOldPassword_CancelsOpenMails_AndIsRateLimited()
    {
        var organization = AddOrganization();
        var first = await new CreateUserHandler(_store, _invitations, _context)
            .HandleAsync(new CreateUserRequest(organization.Id, "First", "first@example.com", UserRole.OrgAdmin), default);
        _store.Users.Single().InvitationPasswordHash.ShouldNotBeNull(); // issued while e-mail was off

        _outbox.Enabled = true;
        var handler = new ResendInvitationHandler(_store, _invitations, _context, _outbox);
        var resent = await handler.HandleAsync(first.UserId, default);

        resent.EmailQueued.ShouldBeTrue();
        resent.TemporaryPassword.ShouldBeNull();
        _store.Users.Single().InvitationPasswordHash.ShouldBeNull(); // the old temporary password no longer works
        _outbox.Cancelled.ShouldBe(new[] { first.UserId });
        _outbox.Queued.Single().Kind.ShouldBe(EmailKind.CredentialResend);

        _outbox.RecentCount = UserInvitations.MaxEmailsPerDay;
        (await Should.ThrowAsync<BusinessRuleException>(() => handler.HandleAsync(first.UserId, default))).Code.ShouldBe("invitation_rate_limited");
    }

    [Fact]
    public async Task UpdateUser_ChecksSeatsWhenTheRoleChanges_AndNeverTouchesSuperAdmins()
    {
        var organization = AddOrganization(allowances: new Allowances(1, 1, 3));
        var create = new CreateUserHandler(_store, _invitations, _context);
        await create.HandleAsync(new CreateUserRequest(organization.Id, "Admin", "admin@example.com", UserRole.OrgAdmin), default);
        var analyst = await create.HandleAsync(new CreateUserRequest(organization.Id, "Analyst", "analyst@example.com", UserRole.Analyst), default);
        var handler = new UpdateUserHandler(_store, _context);

        (await Should.ThrowAsync<BusinessRuleException>(() => handler.HandleAsync(analyst.UserId, new UpdateUserRequest("Analyst", UserRole.OrgAdmin), default)))
            .Code.ShouldBe("seat_allowance_reached");

        var superAdmin = User.InviteSuperAdmin(EmailAddress.Create("root@example.com"), "Root");
        _store.Users.Add(superAdmin);
        await Should.ThrowAsync<NotFoundException>(() => handler.HandleAsync(superAdmin.Id, new UpdateUserRequest("Root", UserRole.Analyst), default));
        await Should.ThrowAsync<NotFoundException>(() => new SetUserSuspendedHandler(_store, _context).HandleAsync(superAdmin.Id, true, default));
    }

    // ── Identifiers ───────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task AddedIdentifiers_AreVerifiedAutomatically_AndScannedOncePerModule()
    {
        var organization = AddOrganization(allowances: new Allowances(1, 1, 10));

        await new AddIdentifiersHandler(_store, _context, _onboarding).HandleAsync(
            organization.Id,
            new AddIdentifiersRequest([new IdentifierInput("domain", "a.example.com"), new IdentifierInput("domain", "b.example.com"), new IdentifierInput("keyword", "Acme Pay")]),
            default);

        _store.Identifiers.ShouldAllBe(i => i.Status == VerificationStatus.Verified);
        var request = _queue.Requests.Single(); // one scan per module, covering every verified domain
        request.ModuleCode.ShouldBe("assetscope");
        request.Trigger.ShouldBe(ScanTrigger.Onboarding);
    }

    [Fact]
    public async Task ValuesOfAnotherOrganisation_AreHeldForReview_AndNotScanned()
    {
        var other = AddOrganization("Other");
        _store.Identifiers.Add(Identifier.Submit(other.Id, "domain", "shared.example.com"));
        var organization = AddOrganization();

        await new AddIdentifiersHandler(_store, _context, _onboarding).HandleAsync(
            organization.Id, new AddIdentifiersRequest([new IdentifierInput("domain", "shared.example.com")]), default);

        var held = _store.Identifiers.Single(i => i.OrganizationId == organization.Id);
        held.Status.ShouldBe(VerificationStatus.Pending);
        held.ReviewNote.ShouldBe(IdentifierOnboarding.SharedValueNote);
        _queue.Requests.ShouldBeEmpty();
        _store.Audit.Last().Summary.ShouldContain("1 held for ownership review");
    }

    [Fact]
    public async Task OrganisationsThatCannotScanYet_GetVerifiedIdentifiers_ButNoScanUntilTheyCan()
    {
        var organization = AddOrganization();
        organization.SetScanning(false);

        await new AddIdentifiersHandler(_store, _context, _onboarding).HandleAsync(
            organization.Id, new AddIdentifiersRequest([new IdentifierInput("domain", "a.example.com")]), default);

        _store.Identifiers.Single().Status.ShouldBe(VerificationStatus.Verified);
        _queue.Requests.ShouldBeEmpty(); // the Worker's scheduler queues the first scan once scanning is enabled
    }

    [Fact]
    public async Task AddIdentifiers_RejectsDuplicatesAndRespectsTheAllowance()
    {
        var organization = AddOrganization(allowances: new Allowances(1, 1, 2));
        var handler = new AddIdentifiersHandler(_store, _context, _onboarding);

        (await handler.HandleAsync(organization.Id, new AddIdentifiersRequest([new IdentifierInput("domain", "a.example.com")]), default)).Added.ShouldBe(1);
        await Should.ThrowAsync<ValidationException>(() => handler.HandleAsync(organization.Id, new AddIdentifiersRequest([new IdentifierInput("domain", "A.example.com")]), default));
        (await Should.ThrowAsync<BusinessRuleException>(() => handler.HandleAsync(
            organization.Id,
            new AddIdentifiersRequest([new IdentifierInput("domain", "b.example.com"), new IdentifierInput("domain", "c.example.com")]),
            default))).Code.ShouldBe("identifier_allowance_reached");
    }

    [Fact]
    public async Task ReviewAndRemoveIdentifiers_AreRecorded()
    {
        var organization = AddOrganization();
        var identifier = Identifier.Submit(organization.Id, "domain", "a.example.com");
        _store.Identifiers.Add(identifier);

        await new ReviewIdentifierHandler(_store, _context, _onboarding).HandleAsync(identifier.Id, new ReviewIdentifierRequest(true, "PoA 2026/14"), default);
        identifier.Status.ShouldBe(VerificationStatus.Verified);
        identifier.ReviewedBy.ShouldBe(AdminId);

        await new RemoveIdentifierHandler(_store, _context).HandleAsync(identifier.Id, withResults: false, default);
        _store.Removed.ShouldContain(identifier);
        _store.Purged.ShouldBeEmpty(); // only the identifier: its results stay in the tool
        _store.Audit.Select(a => a.Action).ShouldBe(new[] { "identifier.verified", "identifier.removed" });
    }

    [Fact]
    public async Task RemoveIdentifierWithData_DeletesItsResults_AndIsRecorded()
    {
        var organization = AddOrganization();
        var identifier = Identifier.Submit(organization.Id, "domain", "b.example.com");
        _store.Identifiers.Add(identifier);

        await new RemoveIdentifierHandler(_store, _context).HandleAsync(identifier.Id, withResults: true, default);

        _store.Purged.ShouldBe(new object[] { identifier });
        _store.Removed.ShouldContain(identifier);
        var audit = _store.Audit.Single();
        audit.Action.ShouldBe("identifier.removed-with-data");
        audit.Summary.ShouldBe("Identifier and its data removed: b.example.com (3 findings deleted)");
    }

    // ── Takedowns ─────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Takedowns_CannotBeDueInThePast_AndStatusChangesAreAudited()
    {
        var organization = AddOrganization();
        var file = new FileTakedownHandler(_store, _context);

        (await Should.ThrowAsync<BusinessRuleException>(() =>
            file.HandleAsync(new FileTakedownRequest(organization.Id, "Phishing", "Look-alike", "https://x.example.net", TakedownPriority.High, Today.AddDays(-1)), default)))
            .Code.ShouldBe("invalid_date");

        var result = await file.HandleAsync(new FileTakedownRequest(organization.Id, "Phishing", "Look-alike", "https://x.example.net", TakedownPriority.High, Today.AddDays(3)), default);
        result.Reference.ShouldStartWith("TKD-2026-");

        await new UpdateTakedownHandler(_store, _context).HandleAsync(result.Id, new UpdateTakedownRequest(TakedownStatus.TakenDown, "Removed by host"), default);
        _store.Takedowns.Single().ResolvedAt.ShouldBe(Now);
        _store.Audit.Last().Summary.ShouldContain("SubmittedToHost → TakenDown");
    }

    // ── Fakes ─────────────────────────────────────────────────────────────────────────────────────────

    private sealed class FakeCurrentUser(Guid id) : ICurrentUser
    {
        public Guid? UserId => id;

        public bool IsSuperAdmin => true;
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private sealed class FakeEmailOutbox : IEmailOutbox
    {
        public bool Enabled { get; set; }

        public int RecentCount { get; set; }

        public List<(EmailKind Kind, Guid UserId, Guid? OrganizationId)> Queued { get; } = [];

        public List<Guid> Cancelled { get; } = [];

        public void Queue(EmailKind kind, Guid userId, Guid? organizationId) => Queued.Add((kind, userId, organizationId));

        public Task CancelOpenAsync(Guid userId, string reason, CancellationToken cancellationToken)
        {
            Cancelled.Add(userId);
            return Task.CompletedTask;
        }

        public Task<int> CountQueuedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken cancellationToken) =>
            Task.FromResult(RecentCount);
    }

    private sealed class FakeHasher : IPasswordHasher
    {
        public string Hash(string password) => $"hash:{password}";

        public PasswordVerification Verify(string hash, string password) =>
            hash == $"hash:{password}" ? PasswordVerification.Success : PasswordVerification.Failed;
    }

    [Fact]
    public async Task VerifyingADomain_QueuesTheFirstAssetScopeScan()
    {
        var organization = AddOrganization();
        var domain = Identifier.Submit(organization.Id, "domain", "a.example.com");
        _store.Identifiers.Add(domain);

        await new ReviewIdentifierHandler(_store, _context, _onboarding).HandleAsync(domain.Id, new ReviewIdentifierRequest(true, null), default);

        _queue.Requests.Single().ShouldBe(new ScanRequest(organization.Id, "assetscope", null, ScanTrigger.Onboarding, AdminId, domain.Id));
    }

    [Fact]
    public async Task AnIpAddressIdentifier_QueuesTheModulesThatScanAddresses()
    {
        var organization = Organization.Create(
            "ORG-2026-90",
            "Multi",
            Today,
            new Allowances(1, 1, 10),
            new SubscriptionTerms(PlanTier.Starter, SubscriptionTerm.OneYear, Today, SubscriptionTerms.EndFor(Today, SubscriptionTerm.OneYear), 100),
            ["assetscope", "mailshield"]);
        _store.Organizations.Add(organization);
        var address = Identifier.Submit(organization.Id, "ip-address", "8.8.8.8");
        var subdomain = Identifier.Submit(organization.Id, "subdomain", "shop.example.com");
        address.Approve(AdminId, Now, null);
        subdomain.Approve(AdminId, Now, null);

        await _onboarding.QueueFirstScansAsync(organization, [address], default);

        // Asset Radar scans addresses too (IP History, Tech Fingerprint); Mail Defense works on names only.
        _queue.Requests.Select(r => r.ModuleCode).ShouldBe(["assetscope"]);

        _queue.Requests.Clear();
        await _onboarding.QueueFirstScansAsync(organization, [subdomain], default);
        _queue.Requests.Select(r => r.ModuleCode).ShouldBe(["assetscope", "mailshield"], ignoreOrder: true);
    }

    [Fact]
    public async Task NoOnboardingScan_ForRejections_OtherTypes_OrOrganisationsThatCannotScan()
    {
        var organization = AddOrganization();
        var rejected = Identifier.Submit(organization.Id, "domain", "a.example.com");
        var keyword = Identifier.Submit(organization.Id, "keyword", "Acme Pay");
        var paused = Identifier.Submit(organization.Id, "domain", "b.example.com");
        _store.Identifiers.AddRange([rejected, keyword, paused]);
        var handler = new ReviewIdentifierHandler(_store, _context, _onboarding);

        await handler.HandleAsync(rejected.Id, new ReviewIdentifierRequest(false, "Not theirs"), default);
        await handler.HandleAsync(keyword.Id, new ReviewIdentifierRequest(true, null), default);
        organization.SetScanning(false);
        await handler.HandleAsync(paused.Id, new ReviewIdentifierRequest(true, null), default);

        _queue.Requests.ShouldBeEmpty();
    }

    private sealed class FakeScanQueue : IScanQueue
    {
        public List<ScanRequest> Requests { get; } = [];

        public Guid NextId { get; } = Guid.NewGuid();

        /// <summary>When set, every request is "skipped" with this reason (as the real pre-checks would).</summary>
        public string? SkipWith { get; set; }

        public Task<ScanQueueResult> EnqueueAsync(ScanRequest request, CancellationToken cancellationToken)
        {
            if (SkipWith is not null)
            {
                return Task.FromResult(new ScanQueueResult(Guid.NewGuid(), ScanStatus.Skipped, SkipWith, false));
            }

            Requests.Add(request);
            return Task.FromResult(new ScanQueueResult(NextId, ScanStatus.Queued, null, false));
        }

        public Task<bool> CancelAsync(Guid organizationId, Guid scanId, CancellationToken cancellationToken) => Task.FromResult(false);
    }

    private sealed class FakeSettings : IPlatformSettings
    {
        public Task<int> GetIntAsync(string key, int defaultValue, CancellationToken cancellationToken) => Task.FromResult(defaultValue);

        public Task<bool> GetBoolAsync(string key, bool defaultValue, CancellationToken cancellationToken) => Task.FromResult(defaultValue);
    }

    private sealed class FakeSeatScope(FakeAdminStore store) : ISeatChangeScope
    {
        public Task CommitAsync(CancellationToken cancellationToken)
        {
            store.SeatCommits++;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            store.OpenSeatScopes--;
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>In-memory IAdminStore with the same semantics as the EF implementation (soft delete = removed from lists).</summary>
    private sealed class FakeAdminStore : IAdminStore
    {
        private static readonly IdentifierTypeRule[] Types =
        [
            new("domain", "Domain", "domain"),
            new("ip-address", "IP Address", "public-ip"),
            new("keyword", "Keyword", "keyword"),
        ];

        private int _sequence;

        public List<Organization> Organizations { get; } = [];

        public List<SubscriptionEvent> Events { get; } = [];

        public List<User> Users { get; } = [];

        public List<Identifier> Identifiers { get; } = [];

        public List<ModuleScanSetting> ScanSettings { get; } = [];

        public List<Takedown> Takedowns { get; } = [];

        public List<AuditEntry> Audit { get; } = [];

        public List<object> Removed { get; } = [];

        public int Saves { get; private set; }

        public Task<Organization?> FindOrganizationAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Organizations.Except(Removed.OfType<Organization>()).SingleOrDefault(o => o.Id == id));

        public Task<bool> OrganizationNameExistsAsync(string name, Guid? exceptId, CancellationToken cancellationToken) =>
            Task.FromResult(Organizations.Any(o => string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase) && o.Id != exceptId));

        public Task<string> NextReferenceAsync(ReferenceKind kind, int year, CancellationToken cancellationToken)
        {
            var prefix = kind switch
            {
                ReferenceKind.Organization => "ORG",
                ReferenceKind.User => "UR",
                _ => "TKD",
            };
            return Task.FromResult(string.Create(CultureInfo.InvariantCulture, $"{prefix}-{year}-{++_sequence:000}"));
        }

        public List<Guid> SeatLocks { get; } = [];

        public int SeatCommits { get; set; }

        public int OpenSeatScopes { get; set; }

        public int UsersCreatedToday { get; set; }

        public Task<ISeatChangeScope> BeginSeatChangeAsync(Guid organizationId, CancellationToken cancellationToken)
        {
            SeatLocks.Add(organizationId);
            OpenSeatScopes++;
            return Task.FromResult<ISeatChangeScope>(new FakeSeatScope(this));
        }

        public Task<int> CountUsersCreatedSinceAsync(Guid organizationId, DateTimeOffset since, CancellationToken cancellationToken) =>
            Task.FromResult(UsersCreatedToday);

        public Task<OrganizationUsage> GetUsageAsync(Guid organizationId, CancellationToken cancellationToken)
        {
            var users = Users.Where(u => u.OrganizationId == organizationId && u.Status != UserStatus.Disabled).ToList();
            return Task.FromResult(new OrganizationUsage(
                users.Count(u => u.Role == UserRole.OrgAdmin),
                users.Count(u => u.Role == UserRole.Analyst),
                LiveIdentifiers().Count(i => i.OrganizationId == organizationId && i.Status != VerificationStatus.Rejected)));
        }

        public Task<User?> FindUserAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Users.SingleOrDefault(u => u.Id == id));

        public Task<bool> EmailExistsAsync(string normalisedEmail, Guid? exceptUserId, CancellationToken cancellationToken) =>
            Task.FromResult(Users.Any(u => u.Email == normalisedEmail && u.Id != exceptUserId));

        public Task<IReadOnlyList<User>> GetOrganizationUsersAsync(Guid organizationId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<User>>(Users.Where(u => u.OrganizationId == organizationId).ToList());

        public Task<Identifier?> FindIdentifierAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(LiveIdentifiers().SingleOrDefault(i => i.Id == id));

        public Task<IReadOnlySet<string>> GetIdentifierKeysAsync(Guid organizationId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlySet<string>>(LiveIdentifiers().Where(i => i.OrganizationId == organizationId).Select(i => $"{i.TypeCode}|{i.Value}").ToHashSet());

        public Task<IReadOnlySet<string>> GetIdentifierKeysOfOtherOrganizationsAsync(Guid organizationId, IReadOnlyCollection<string> values, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlySet<string>>(LiveIdentifiers()
                .Where(i => i.OrganizationId != organizationId && i.Status != VerificationStatus.Rejected && values.Contains(i.Value))
                .Select(i => $"{i.TypeCode}|{i.Value}")
                .ToHashSet());

        public Task<IReadOnlyList<IdentifierTypeRule>> GetIdentifierTypesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<IdentifierTypeRule>>(Types);

        public Task<IReadOnlySet<string>> GetModuleCodesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlySet<string>>(new HashSet<string> { "assetscope", "surfacewatch", "mailshield" });

        public Task<ModuleScanSetting?> FindScanSettingAsync(Guid organizationId, string moduleCode, CancellationToken cancellationToken) =>
            Task.FromResult(ScanSettings.SingleOrDefault(s => s.OrganizationId == organizationId && s.ModuleCode == moduleCode));

        public Task<Takedown?> FindTakedownAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Takedowns.SingleOrDefault(t => t.Id == id));

        public void Add(Organization organization) => Organizations.Add(organization);

        public void Add(SubscriptionEvent subscriptionEvent) => Events.Add(subscriptionEvent);

        public void Add(User user) => Users.Add(user);

        public void Add(Identifier identifier) => Identifiers.Add(identifier);

        public void Add(ModuleScanSetting setting) => ScanSettings.Add(setting);

        public void Add(Takedown takedown) => Takedowns.Add(takedown);

        public void Add(AuditEntry entry) => Audit.Add(entry);

        public void Remove(Organization organization) => Removed.Add(organization);

        public void Remove(Identifier identifier) => Removed.Add(identifier);

        /// <summary>Identifiers removed with their data (the real store deletes the results in the database).</summary>
        public List<object> Purged { get; } = [];

        public Task<int> RemoveWithResultsAsync(Identifier identifier, Action<int> beforeSave, CancellationToken cancellationToken) =>
            Purge(identifier, beforeSave);

        public Task<int> RemoveWithResultsAsync(Organization organization, Action<int> beforeSave, CancellationToken cancellationToken) =>
            Purge(organization, beforeSave);

        private Task<int> Purge(object removed, Action<int> beforeSave)
        {
            Purged.Add(removed);
            Removed.Add(removed);
            beforeSave(3);
            Saves++;
            return Task.FromResult(3);
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            Saves++;
            return Task.CompletedTask;
        }

        private IEnumerable<Identifier> LiveIdentifiers() => Identifiers.Except(Removed.OfType<Identifier>());
    }
}