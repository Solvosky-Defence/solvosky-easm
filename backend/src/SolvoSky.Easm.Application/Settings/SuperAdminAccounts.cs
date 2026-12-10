using FluentValidation;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Domain.Identity;

namespace SolvoSky.Easm.Application.Settings;

// Super Admins tab (SRS FR-ADM-USR-03, FR-ADM-SET-03, SEC-AUTH-11): accounts, two-step verification and sessions.
// Everything that gives or takes access asks for the acting person's password and authenticator code again.

/// <param name="IsCurrent">The session this request was made with.</param>
public sealed record SuperAdminSessionDto(Guid Id, DateTimeOffset StartedAt, DateTimeOffset LastSeenAt, string? IpAddress, string? UserAgent, bool IsCurrent);

public sealed record SuperAdminDto(
    Guid Id,
    string Name,
    string Email,
    UserStatus Status,
    bool HasMfa,
    DateTimeOffset? LastSignInAt,
    bool IsYou,
    IReadOnlyList<SuperAdminSessionDto> Sessions);

/// <param name="Password">The acting Super Admin's own password.</param>
/// <param name="Code">Their current authenticator code.</param>
public sealed record ConfirmIdentityRequest(string? Password, string? Code);

public sealed record AddSuperAdminRequest(string Name, string Email, string? Password, string? Code);

/// <summary>The temporary password is returned once and never stored in readable form.</summary>
public sealed record SuperAdminInvitation(Guid UserId, string Email, string TemporaryPassword, DateTimeOffset ExpiresAt);

public sealed class ConfirmIdentityRequestValidator : AbstractValidator<ConfirmIdentityRequest>
{
    public ConfirmIdentityRequestValidator()
    {
        RuleFor(x => x.Password).Must(p => p is { Length: > 0 and <= 1024 }).WithMessage("Enter your password.");
        RuleFor(x => x.Code).SafeText(20);
    }
}

public sealed class AddSuperAdminRequestValidator : AbstractValidator<AddSuperAdminRequest>
{
    public AddSuperAdminRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().SafeText(User.DisplayNameMaxLength);
        RuleFor(x => x.Email).NotEmpty().Must(e => EmailAddress.TryCreate(e, out _)).WithMessage("Enter a valid e-mail address.");
        RuleFor(x => x.Password).Must(p => p is { Length: > 0 and <= 1024 }).WithMessage("Enter your password.");
        RuleFor(x => x.Code).SafeText(20);
    }
}

/// <summary>Super Admin accounts and their sessions (implemented in Infrastructure).</summary>
public interface ISuperAdminStore
{
    Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Sessions of Super Admins that are not revoked or expired.</summary>
    Task<IReadOnlyList<UserSession>> ListOpenSessionsAsync(DateTimeOffset now, CancellationToken cancellationToken);

    Task<bool> AnyOtherActiveAsync(Guid exceptUserId, CancellationToken cancellationToken);
}

public sealed class ListSuperAdminsHandler(ISuperAdminStore superAdmins, AdminContext context)
{
    public async Task<IReadOnlyList<SuperAdminDto>> HandleAsync(Guid? currentSessionId, CancellationToken cancellationToken)
    {
        var now = context.Now;
        var users = await superAdmins.ListAsync(cancellationToken);
        var sessions = (await superAdmins.ListOpenSessionsAsync(now, cancellationToken)).ToLookup(s => s.UserId);

        return users
            .Select(u => new SuperAdminDto(
                u.Id,
                u.DisplayName,
                u.Email,
                u.Status,
                u.HasMfa,
                u.LastSignInAt,
                u.Id == context.ActorId,
                sessions[u.Id]
                    // Same rule as the per-request session check: idle or outdated sessions no longer work.
                    .Where(s => u.Status == UserStatus.Active && s.IsActive(now) && s.SecurityStamp == u.SecurityStamp)
                    .OrderByDescending(s => s.LastSeenAt)
                    .Select(s => new SuperAdminSessionDto(s.Id, s.StartedAt, s.LastSeenAt, s.IpAddress, s.UserAgent, s.Id == currentSessionId))
                    .ToList()))
            .ToList();
    }
}

internal static class SuperAdminChecks
{
    public static async Task<User> LoadAsync(IAdminStore store, Guid id, CancellationToken cancellationToken) =>
        await store.FindUserAsync(id, cancellationToken) is { IsSuperAdmin: true } user ? user : throw new NotFoundException("Super Admin");
}

/// <summary>
/// Adds a Super Admin. The temporary password is shown once to the person who adds them and is never e-mailed: an
/// account with access to every organisation should be handed over directly.
/// </summary>
public sealed class AddSuperAdminHandler(IAdminStore store, AdminContext context, UserInvitations invitations, Reauthentication reauthentication)
{
    public async Task<SuperAdminInvitation> HandleAsync(AddSuperAdminRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await reauthentication.ConfirmAsync(request.Password, request.Code, cancellationToken);

        var email = EmailAddress.Create(request.Email);
        if (await store.EmailExistsAsync(email.Value, null, cancellationToken))
        {
            // Keep the used authenticator code marked as used.
            await store.SaveChangesAsync(cancellationToken);
            throw new ConflictException("email_in_use", "An account with this email address already exists.");
        }

        var user = User.InviteSuperAdmin(email, request.Name);
        var temporaryPassword = await invitations.IssueAsync(user, cancellationToken);
        store.Add(user);
        context.Audit(null, "super-admin.added", $"Super Admin added: {user.Email}", "user", user.Id);
        await store.SaveChangesAsync(cancellationToken);
        return new SuperAdminInvitation(user.Id, user.Email, temporaryPassword, user.InvitationExpiresAt!.Value);
    }
}

/// <summary>A new temporary password for a Super Admin who has not finished the first sign-in; the old one stops working.</summary>
public sealed class ReissueSuperAdminPasswordHandler(IAdminStore store, AdminContext context, UserInvitations invitations, Reauthentication reauthentication)
{
    public async Task<SuperAdminInvitation> HandleAsync(Guid id, ConfirmIdentityRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await SuperAdminChecks.LoadAsync(store, id, cancellationToken);
        if (user.Status is not (UserStatus.PendingInvitation or UserStatus.SetupPending))
        {
            throw new BusinessRuleException("invitation_not_possible", "Not possible", "Only a Super Admin who has not finished the first sign-in can get a new temporary password.");
        }

        await reauthentication.ConfirmAsync(request.Password, request.Code, cancellationToken);
        var temporaryPassword = await invitations.IssueAsync(user, cancellationToken);
        context.Audit(null, "super-admin.password-reissued", $"New temporary password for Super Admin {user.Email} (the previous one stopped working)", "user", user.Id);
        await store.SaveChangesAsync(cancellationToken);
        return new SuperAdminInvitation(user.Id, user.Email, temporaryPassword, user.InvitationExpiresAt!.Value);
    }
}

/// <summary>Disabling ends every session at once. Nobody can disable themselves, and one active Super Admin always remains.</summary>
public sealed class SetSuperAdminDisabledHandler(IAdminStore store, ISuperAdminStore superAdmins, AdminContext context, Reauthentication reauthentication)
{
    public async Task HandleAsync(Guid id, bool disable, ConfirmIdentityRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await SuperAdminChecks.LoadAsync(store, id, cancellationToken);
        if (disable == (user.Status == UserStatus.Disabled))
        {
            return;
        }

        if (disable && user.Id == context.ActorId)
        {
            throw new BusinessRuleException("cannot_disable_yourself", "Not possible", "You cannot disable your own account. Ask another Super Admin.");
        }

        if (disable && !await superAdmins.AnyOtherActiveAsync(user.Id, cancellationToken))
        {
            throw new BusinessRuleException("last_super_admin", "Not possible", "At least one active Super Admin must remain.");
        }

        await reauthentication.ConfirmAsync(request.Password, request.Code, cancellationToken);
        if (disable)
        {
            user.Disable(context.Now);
        }
        else
        {
            user.Reactivate();
        }

        context.Audit(null, disable ? "super-admin.disabled" : "super-admin.reactivated", $"Super Admin {(disable ? "disabled" : "reactivated")}: {user.Email}", "user", user.Id);
        await store.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Signs a Super Admin out on one device. It only removes access, so it needs no extra password.</summary>
public sealed class EndSuperAdminSessionHandler(IAdminStore store, IAuthStore sessions, AdminContext context)
{
    public async Task HandleAsync(Guid id, Guid sessionId, Guid? currentSessionId, CancellationToken cancellationToken)
    {
        var user = await SuperAdminChecks.LoadAsync(store, id, cancellationToken);
        var session = await sessions.FindSessionAsync(sessionId, cancellationToken);
        if (session is null || session.UserId != user.Id)
        {
            throw new NotFoundException("session");
        }

        if (session.Id == currentSessionId)
        {
            throw new BusinessRuleException("current_session", "Not possible", "This is the session you are using. Use Sign out instead.");
        }

        if (session.RevokedAt is not null)
        {
            return;
        }

        session.Revoke(context.Now, "ended_by_super_admin");
        context.Audit(null, "super-admin.session-ended", $"Session ended for Super Admin {user.Email}", "user", user.Id);
        await store.SaveChangesAsync(cancellationToken);
    }
}