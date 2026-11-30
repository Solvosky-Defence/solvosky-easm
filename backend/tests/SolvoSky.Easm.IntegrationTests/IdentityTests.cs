using FluentValidation;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Tenancy;
using SolvoSky.Easm.IntegrationTests.Infrastructure;

namespace SolvoSky.Easm.IntegrationTests;

/// <summary>B2/B14: identity tables, database rules and the one-time Super Admin command against real PostgreSQL.</summary>
public sealed class IdentityTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private async Task<CreateSuperAdminResult> CreateSuperAdminAsync(string email, bool additional)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<CreateSuperAdminHandler>();
        return await handler.HandleAsync(new CreateSuperAdminCommand(email, "Platform Admin", additional), CancellationToken.None);
    }

    [Fact]
    public async Task CreateSuperAdmin_StoresPendingAccountWithHashedTemporaryPasswordOnly()
    {
        var result = await CreateSuperAdminAsync("First.Admin@Example.com", additional: true);

        var user = await factory.WithDbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == result.UserId));

        user.Email.ShouldBe("first.admin@example.com");
        user.Role.ShouldBe(UserRole.SuperAdmin);
        user.Status.ShouldBe(UserStatus.PendingInvitation);
        user.OrganizationId.ShouldBeNull();
        user.PasswordHash.ShouldBeNull();
        user.InvitationPasswordHash.ShouldNotBeNull();
        user.InvitationPasswordHash!.ShouldNotContain(result.TemporaryPassword);
        user.CreatedAt.ShouldNotBe(default);

        await using var scope = factory.Services.CreateAsyncScope();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        hasher.Verify(user.InvitationPasswordHash!, result.TemporaryPassword).ShouldBe(PasswordVerification.Success);

        // Platform setting invitation.expiry-hours = 24 (spec: temporary password valid 24 hours).
        (result.ExpiresAt - user.InvitationSentAt!.Value).TotalHours.ShouldBe(24, tolerance: 0.001);
    }

    [Fact]
    public async Task CreateSuperAdmin_SecondOneNeedsTheAdditionalFlag()
    {
        await CreateSuperAdminAsync("owner@example.com", additional: true);

        var ex = await Should.ThrowAsync<ConflictException>(() => CreateSuperAdminAsync("another@example.com", additional: false));

        ex.Code.ShouldBe("super_admin_exists");
    }

    [Fact]
    public async Task CreateSuperAdmin_RejectsDuplicateEmailInAnyLetterCase()
    {
        await CreateSuperAdminAsync("dup@example.com", additional: true);

        var ex = await Should.ThrowAsync<ConflictException>(() => CreateSuperAdminAsync("DUP@example.com", additional: true));

        ex.Code.ShouldBe("email_in_use");
    }

    [Fact]
    public async Task CreateSuperAdmin_ValidatesInput()
    {
        await Should.ThrowAsync<ValidationException>(() => CreateSuperAdminAsync("not-an-email", additional: true));
    }

    [Fact]
    public async Task Database_RejectsOrganisationUserWithoutOrganisation()
    {
        // The check constraint is a second layer behind the domain rules (defence in depth).
        var ex = await Should.ThrowAsync<Npgsql.PostgresException>(() => factory.WithDbAsync(db => db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO identity.users (id, email, display_name, role, organization_id, status, security_stamp,
                invitation_count, failed_sign_in_count, created_at, updated_at)
            VALUES (gen_random_uuid(), 'x@example.com', 'X', 'Analyst', NULL, 'PendingInvitation', 'stamp', 0, 0, now(), now())
            """)));

        ex.SqlState.ShouldBe("23514"); // check_violation
    }

    [Fact]
    public async Task OrganisationUsers_AreLinkedToTheirOrganisation()
    {
        var (organizationId, userId) = await factory.WithDbAsync(async db =>
        {
            var organization = Organization.Create($"Example Bank {Guid.NewGuid():N}");
            var user = User.InviteOrganizationUser(EmailAddress.Create($"{Guid.NewGuid():N}@example.com"), "Org Admin", UserRole.OrgAdmin, organization.Id);
            db.Organizations.Add(organization);
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return (organization.Id, user.Id);
        });

        var stored = await factory.WithDbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == userId));
        stored.OrganizationId.ShouldBe(organizationId);
        stored.Role.ShouldBe(UserRole.OrgAdmin);
    }
}