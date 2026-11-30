using FluentValidation.TestHelper;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Operations;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.UnitTests.Admin;

/// <summary>Input validation of every CPanel request (shape only – business rules are covered by AdminHandlerTests).</summary>
public sealed class AdminValidatorTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    private static CreateOrganizationRequest ValidOrganization() => new(
        "Acme Technologies",
        PlanTier.Professional,
        new AllowancesDto(1, 24, 100),
        SubscriptionTerm.OneYear,
        Today,
        null,
        450000.50m,
        ["assetscope"],
        [new IdentifierInput("domain", "acme.example.com")],
        new FirstAdminInput("Aarav Shah", "aarav@acme.example.com"));

    [Fact]
    public void CreateOrganization_AcceptsAValidRequest() =>
        new CreateOrganizationRequestValidator().TestValidate(ValidOrganization()).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void CreateOrganization_RejectsBadInput()
    {
        var validator = new CreateOrganizationRequestValidator();

        validator.TestValidate(ValidOrganization() with { Name = "" }).ShouldHaveValidationErrorFor(x => x.Name);
        validator.TestValidate(ValidOrganization() with { Name = "Acme\u0000Corp" }).ShouldHaveValidationErrorFor(x => x.Name);
        validator.TestValidate(ValidOrganization() with { Name = new string('a', 151) }).ShouldHaveValidationErrorFor(x => x.Name);
        validator.TestValidate(ValidOrganization() with { Plan = (PlanTier)99 }).ShouldHaveValidationErrorFor(x => x.Plan);
        validator.TestValidate(ValidOrganization() with { Term = SubscriptionTerm.Custom, EndsOn = null }).ShouldHaveValidationErrorFor(x => x.EndsOn);
        validator.TestValidate(ValidOrganization() with { Amount = -1 }).ShouldHaveValidationErrorFor(x => x.Amount);
        validator.TestValidate(ValidOrganization() with { Amount = 1.001m }).ShouldHaveValidationErrorFor(x => x.Amount);
        validator.TestValidate(ValidOrganization() with { Modules = [] }).ShouldHaveValidationErrorFor(x => x.Modules);
        validator.TestValidate(ValidOrganization() with { Modules = [new string('m', 51)] }).ShouldHaveValidationErrorFor(x => x.Modules);
        validator.TestValidate(ValidOrganization() with { Allowances = new AllowancesDto(0, 1, 1) }).ShouldHaveValidationErrorFor(x => x.Allowances);
        validator.TestValidate(ValidOrganization() with { Identifiers = Enumerable.Repeat(new IdentifierInput("keyword", "abc"), 1001).ToList() })
            .ShouldHaveValidationErrorFor(x => x.Identifiers);
    }

    [Fact]
    public void UpdateOrganization_RequiresNameModulesAndValidAllowances()
    {
        var validator = new UpdateOrganizationRequestValidator();
        var valid = new UpdateOrganizationRequest("Acme", Today, ["assetscope"], new AllowancesDto(1, 0, 1));

        validator.TestValidate(valid).ShouldNotHaveAnyValidationErrors();
        validator.TestValidate(valid with { Modules = [] }).ShouldHaveValidationErrorFor(x => x.Modules);
        validator.TestValidate(valid with { Allowances = new AllowancesDto(1, -1, 1) }).ShouldHaveValidationErrorFor(x => x.Allowances);
    }

    [Fact]
    public void Subscriptions_RequireValidEnumsDatesAndAmounts()
    {
        var change = new ChangeSubscriptionRequestValidator();
        var request = new ChangeSubscriptionRequest(PlanTier.Starter, ["assetscope"], SubscriptionTerm.Custom, Today, Today.AddDays(10), 0, SubscriptionStatus.Active);
        change.TestValidate(request).ShouldNotHaveAnyValidationErrors();
        change.TestValidate(request with { Status = (SubscriptionStatus)42 }).ShouldHaveValidationErrorFor(x => x.Status);
        change.TestValidate(request with { EndsOn = null }).ShouldHaveValidationErrorFor(x => x.EndsOn);

        var renew = new RenewSubscriptionRequestValidator();
        renew.TestValidate(new RenewSubscriptionRequest(true, null, null, SubscriptionTerm.OneYear, Today, null, 10)).ShouldNotHaveAnyValidationErrors();
        renew.TestValidate(new RenewSubscriptionRequest(false, null, null, SubscriptionTerm.OneYear, Today, null, 10)).ShouldHaveValidationErrorFor(x => x.Plan);
        renew.TestValidate(new RenewSubscriptionRequest(false, PlanTier.Starter, [], SubscriptionTerm.OneYear, Today, null, 10)).ShouldHaveValidationErrorFor(x => x.Modules);

        new SetScanModeRequestValidator().TestValidate(new SetScanModeRequest((ScanMode)7)).ShouldHaveValidationErrorFor(x => x.Mode);
    }

    [Theory]
    [InlineData(UserRole.OrgAdmin, true)]
    [InlineData(UserRole.Analyst, true)]
    [InlineData(UserRole.SuperAdmin, false)] // Super Admins are never created through the CPanel
    public void CreateUser_AllowsOnlyOrganisationRoles(UserRole role, bool valid)
    {
        var result = new CreateUserRequestValidator().TestValidate(new CreateUserRequest(Guid.NewGuid(), "Priya Mehta", "priya@example.com", role));
        if (valid)
        {
            result.ShouldNotHaveAnyValidationErrors();
        }
        else
        {
            result.ShouldHaveValidationErrorFor(x => x.Role);
        }
    }

    [Fact]
    public void CreateUser_RejectsBadEmailNameAndMissingOrganisation()
    {
        var validator = new CreateUserRequestValidator();
        var valid = new CreateUserRequest(Guid.NewGuid(), "Priya Mehta", "priya@example.com", UserRole.Analyst);

        validator.TestValidate(valid with { Email = "not-an-email" }).ShouldHaveValidationErrorFor(x => x.Email);
        validator.TestValidate(valid with { Name = " " }).ShouldHaveValidationErrorFor(x => x.Name);
        validator.TestValidate(valid with { OrganizationId = Guid.Empty }).ShouldHaveValidationErrorFor(x => x.OrganizationId);
        new UpdateUserRequestValidator().TestValidate(new UpdateUserRequest("Priya", UserRole.SuperAdmin)).ShouldHaveValidationErrorFor(x => x.Role);
    }

    [Fact]
    public void Identifiers_BulkLimitsAndRejectionReason()
    {
        var add = new AddIdentifiersRequestValidator();
        add.TestValidate(new AddIdentifiersRequest([new IdentifierInput("domain", "example.com")])).ShouldNotHaveAnyValidationErrors();
        add.TestValidate(new AddIdentifiersRequest([])).ShouldHaveValidationErrorFor(x => x.Items);
        add.TestValidate(new AddIdentifiersRequest([new IdentifierInput("", "x")])).IsValid.ShouldBeFalse();

        var review = new ReviewIdentifierRequestValidator();
        review.TestValidate(new ReviewIdentifierRequest(true, null)).ShouldNotHaveAnyValidationErrors();
        review.TestValidate(new ReviewIdentifierRequest(false, null)).ShouldHaveValidationErrorFor(x => x.Note);
        review.TestValidate(new ReviewIdentifierRequest(false, "Domain belongs to someone else")).ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("https://phish.example.net/login", true)]
    [InlineData("http://phish.example.net", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("file:///etc/passwd", false)]
    [InlineData("phish.example.net", false)]
    public void FileTakedown_AcceptsOnlyHttpTargets(string url, bool valid)
    {
        var request = new FileTakedownRequest(Guid.NewGuid(), "Phishing site", "Look-alike domain", url, TakedownPriority.High, Today);
        new FileTakedownRequestValidator().TestValidate(request).IsValid.ShouldBe(valid);
    }

    [Fact]
    public void ListQueries_RejectOversizedPagesAndUnknownValues()
    {
        new OrganizationListQueryValidator().TestValidate(new OrganizationListQuery { PageSize = 101 }).ShouldHaveValidationErrorFor(x => x.PageSize);
        new OrganizationListQueryValidator().TestValidate(new OrganizationListQuery { Status = "Hacked" }).ShouldHaveValidationErrorFor(x => x.Status);
        new OrganizationListQueryValidator().TestValidate(new OrganizationListQuery { Search = new string('a', 101) }).ShouldHaveValidationErrorFor(x => x.Search);
        new UserListQueryValidator().TestValidate(new UserListQuery { Role = (UserRole)9 }).ShouldHaveValidationErrorFor(x => x.Role);
        new TakedownListQueryValidator().TestValidate(new TakedownListQuery { Status = (TakedownStatus)9 }).ShouldHaveValidationErrorFor(x => x.Status);
        new ActivityListQueryValidator()
            .TestValidate(new ActivityListQuery { From = DateTimeOffset.UtcNow, To = DateTimeOffset.UtcNow.AddDays(-1) })
            .ShouldHaveValidationErrorFor(x => x.To);
        new UpdateTakedownRequestValidator().TestValidate(new UpdateTakedownRequest(TakedownStatus.InReview, new string('n', 1001))).ShouldHaveValidationErrorFor(x => x.Note);
    }
}