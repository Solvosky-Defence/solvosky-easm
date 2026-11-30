using FluentValidation;

using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Domain.Identity;

namespace SolvoSky.Easm.Application.Identity;

/// <param name="AllowAdditional">Must be true to create a Super Admin when one already exists (deliberate act).</param>
public sealed record CreateSuperAdminCommand(string Email, string DisplayName, bool AllowAdditional);

/// <summary>The temporary password is returned once to the operator and never stored in readable form.</summary>
public sealed record CreateSuperAdminResult(Guid UserId, string TemporaryPassword, DateTimeOffset ExpiresAt);

public sealed class CreateSuperAdminCommandValidator : AbstractValidator<CreateSuperAdminCommand>
{
    public CreateSuperAdminCommandValidator()
    {
        RuleFor(c => c.Email)
            .NotEmpty()
            .Must(e => EmailAddress.TryCreate(e, out _)).WithMessage("Enter a valid email address.");

        RuleFor(c => c.DisplayName)
            .NotEmpty()
            .MaximumLength(User.DisplayNameMaxLength)
            .Must(n => n is null || !n.Any(char.IsControl)).WithMessage("The name contains invalid characters.");
    }
}

/// <summary>
/// Creates a Super Admin through the controlled internal process (B14, SEC-AUTH-11): there is no default account
/// and no default password in code. The account starts as <see cref="UserStatus.PendingInvitation"/>; the operator
/// gives the one-time temporary password to the person, who must set a password and enrol MFA at first sign-in.
/// </summary>
public sealed partial class CreateSuperAdminHandler(
    IUserStore users,
    IPasswordHasher passwordHasher,
    IPlatformSettings settings,
    IClock clock,
    IValidator<CreateSuperAdminCommand> validator,
    ILogger<CreateSuperAdminHandler> logger)
{
    public async Task<CreateSuperAdminResult> HandleAsync(CreateSuperAdminCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await validator.ValidateAndThrowAsync(command, cancellationToken);

        var email = EmailAddress.Create(command.Email);

        if (!command.AllowAdditional && await users.AnySuperAdminAsync(cancellationToken))
        {
            throw new ConflictException(
                "super_admin_exists",
                "A Super Admin already exists. Use the --additional option to create another one deliberately.");
        }

        if (await users.EmailExistsAsync(email, cancellationToken))
        {
            throw new ConflictException("email_in_use", "An account with this email address already exists.");
        }

        var hours = await settings.GetIntAsync(IdentitySettingKeys.InvitationExpiryHours, 24, cancellationToken);
        var lifetime = TimeSpan.FromHours(Math.Clamp(hours, 1, 72));

        var temporaryPassword = TemporaryPassword.Generate();
        var user = User.InviteSuperAdmin(email, command.DisplayName);
        user.IssueInvitation(passwordHasher.Hash(temporaryPassword), clock.UtcNow, lifetime);

        users.Add(user);
        await users.SaveChangesAsync(cancellationToken);

        // IDs only – never the email or the temporary password (SEC-LOG-01, SEC-DATA-09).
        // Written to the audit log once it exists (B11).
        LogSuperAdminCreated(logger, user.Id);

        return new CreateSuperAdminResult(user.Id, temporaryPassword, user.InvitationExpiresAt!.Value);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Super Admin account {UserId} created through the internal command")]
    private static partial void LogSuperAdminCreated(ILogger logger, Guid userId);
}