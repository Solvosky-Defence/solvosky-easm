using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.UnitTests.Identity;

public sealed class EmailAddressTests
{
    [Theory]
    [InlineData("Admin@Example.COM", "admin@example.com")]
    [InlineData("  first.last+tag@sub.example.co.in ", "first.last+tag@sub.example.co.in")]
    public void TryCreate_NormalisesValidAddresses(string input, string expected)
    {
        EmailAddress.TryCreate(input, out var email).ShouldBeTrue();
        email!.Value.ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("user@localhost")]
    [InlineData("Name <user@example.com>")]
    [InlineData("user name@example.com")]
    [InlineData("user\n@example.com")]
    [InlineData("@example.com")]
    [InlineData("user@.example.com")]
    public void TryCreate_RejectsInvalidAddresses(string? input)
    {
        EmailAddress.TryCreate(input, out _).ShouldBeFalse();
    }

    [Fact]
    public void TryCreate_RejectsOverlongAddresses()
    {
        var input = new string('a', 250) + "@example.com";

        EmailAddress.TryCreate(input, out _).ShouldBeFalse();
    }
}

public sealed class UserTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 6, 0, 0, TimeSpan.Zero);

    [Fact]
    public void InviteSuperAdmin_StartsPendingWithoutOrganisationOrPassword()
    {
        var user = User.InviteSuperAdmin(EmailAddress.Create("admin@example.com"), "  Jane Doe ");

        user.Role.ShouldBe(UserRole.SuperAdmin);
        user.OrganizationId.ShouldBeNull();
        user.Status.ShouldBe(UserStatus.PendingInvitation);
        user.PasswordHash.ShouldBeNull();
        user.DisplayName.ShouldBe("Jane Doe");
        user.SecurityStamp.Length.ShouldBe(64);
    }

    [Fact]
    public void InviteOrganizationUser_RejectsSuperAdminRoleAndEmptyOrganisation()
    {
        var email = EmailAddress.Create("analyst@example.com");

        Should.Throw<ArgumentException>(() => User.InviteOrganizationUser(email, "A", UserRole.SuperAdmin, Guid.NewGuid()));
        Should.Throw<ArgumentException>(() => User.InviteOrganizationUser(email, "A", UserRole.Analyst, Guid.Empty));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Bad\u0007Name")]
    public void Invite_RejectsInvalidDisplayNames(string name)
    {
        Should.Throw<ArgumentException>(() => User.InviteSuperAdmin(EmailAddress.Create("a@example.com"), name));
    }

    [Fact]
    public void IssueInvitation_IsValidUntilExpiry()
    {
        var user = User.InviteSuperAdmin(EmailAddress.Create("admin@example.com"), "Admin");

        user.IssueInvitation("hash-1", Now, TimeSpan.FromHours(24));

        user.HasValidInvitation(Now.AddHours(23)).ShouldBeTrue();
        user.HasValidInvitation(Now.AddHours(24)).ShouldBeFalse();
        user.InvitationCount.ShouldBe(1);
    }

    [Fact]
    public void IssueInvitation_AgainReplacesCredentialAndRotatesSecurityStamp()
    {
        var user = User.InviteSuperAdmin(EmailAddress.Create("admin@example.com"), "Admin");
        user.IssueInvitation("hash-1", Now, TimeSpan.FromHours(24));
        var firstStamp = user.SecurityStamp;

        user.IssueInvitation("hash-2", Now.AddHours(1), TimeSpan.FromHours(24));

        user.InvitationPasswordHash.ShouldBe("hash-2");
        user.SecurityStamp.ShouldNotBe(firstStamp);
        user.InvitationCount.ShouldBe(2);
    }

    [Fact]
    public void Disable_ClearsInvitationAndBlocksNewInvitations()
    {
        var user = User.InviteSuperAdmin(EmailAddress.Create("admin@example.com"), "Admin");
        user.IssueInvitation("hash-1", Now, TimeSpan.FromHours(24));

        user.Disable(Now);

        user.Status.ShouldBe(UserStatus.Disabled);
        user.HasValidInvitation(Now).ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => user.IssueInvitation("hash-2", Now, TimeSpan.FromHours(24)));
    }

    [Fact]
    public void IssueInvitation_RejectsUnsafeLifetimes()
    {
        var user = User.InviteSuperAdmin(EmailAddress.Create("admin@example.com"), "Admin");

        Should.Throw<ArgumentOutOfRangeException>(() => user.IssueInvitation("h", Now, TimeSpan.Zero));
        Should.Throw<ArgumentOutOfRangeException>(() => user.IssueInvitation("h", Now, TimeSpan.FromDays(8)));
    }
}

public sealed class OrganizationTests
{
    [Fact]
    public void Create_IsActiveAndCanBeSuspended()
    {
        var organization = Organization.Create(" Example Bank ");

        organization.Name.ShouldBe("Example Bank");
        organization.IsActive.ShouldBeTrue();

        organization.Suspend(DateTimeOffset.UnixEpoch);
        organization.IsActive.ShouldBeFalse();
    }
}

public sealed class TemporaryPasswordTests
{
    [Fact]
    public void Generate_ReturnsLongUniqueValuesWithoutLookAlikes()
    {
        var values = Enumerable.Range(0, 200).Select(_ => TemporaryPassword.Generate()).ToList();

        values.ShouldAllBe(v => v.Length == TemporaryPassword.Length);
        values.Distinct().Count().ShouldBe(values.Count);
        values.ShouldAllBe(v => !v.Any(c => "0O1lI".Contains(c)));
    }
}