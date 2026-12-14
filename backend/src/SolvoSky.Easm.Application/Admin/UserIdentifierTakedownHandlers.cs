using FluentValidation;

using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Application.Notifications;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Notifications;
using SolvoSky.Easm.Domain.Operations;
using SolvoSky.Easm.Domain.Scope;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.Application.Admin;

// Users (SRS 4.3), identifiers (SRS 4.4) and takedowns (SRS 4.6) managed from the CPanel.

// ── Users ─────────────────────────────────────────────────────────────────────────────────────────────

public sealed record CreateUserRequest(Guid OrganizationId, string Name, string Email, UserRole Role);

public sealed record UpdateUserRequest(string Name, UserRole Role);

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.OrganizationId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().SafeText(User.DisplayNameMaxLength);
        RuleFor(x => x.Email).NotEmpty().Must(e => EmailAddress.TryCreate(e, out _)).WithMessage("Enter a valid email address.");
        RuleFor(x => x.Role).Must(r => r is UserRole.OrgAdmin or UserRole.Analyst).WithMessage("Role must be OrgAdmin or Analyst.");
    }
}

public sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().SafeText(User.DisplayNameMaxLength);
        RuleFor(x => x.Role).Must(r => r is UserRole.OrgAdmin or UserRole.Analyst).WithMessage("Role must be OrgAdmin or Analyst.");
    }
}

/// <summary>
/// Invites organisation users: account in "pending invitation", one-time temporary password (hash stored only),
/// seat allowance checked per role (SRS FR-ADM-USR-05).
/// E-mail on (Email:Enabled): the invitation is queued and the background sender creates the temporary password at the
/// moment it e-mails it – it is never returned to the CPanel or stored in plain text.
/// E-mail off (local fallback, tests): the temporary password is returned once to the Super Admin, as before.
/// </summary>
public sealed class UserInvitations(
    IAdminStore store,
    IPasswordHasher hasher,
    IPlatformSettings settings,
    AdminContext context,
    IEmailOutbox outbox)
{
    /// <summary>At most this many invitation e-mails per user in 24 hours (no inbox flooding).</summary>
    public const int MaxEmailsPerDay = 5;

    public async Task<InvitationResult> InviteAsync(
        Organization organization,
        string name,
        string email,
        UserRole role,
        OrganizationUsage usage,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(organization);
        ArgumentNullException.ThrowIfNull(usage);
        var address = EmailAddress.TryCreate(email, out var parsed) && parsed is not null
            ? parsed
            : throw new BusinessRuleException("invalid_email", "Invalid email", "Enter a valid email address.");

        if (await store.EmailExistsAsync(address.Value, null, cancellationToken))
        {
            throw new ConflictException("email_in_use", "An account with this email address already exists.");
        }

        EnsureSeat(organization, role, usage);

        var user = User.InviteOrganizationUser(address, name, role, organization.Id);
        user.AssignReference(await store.NextReferenceAsync(ReferenceKind.User, context.Today.Year, cancellationToken));

        if (outbox.Enabled)
        {
            store.Add(user);
            outbox.Queue(EmailKind.Invitation, user.Id, organization.Id);
            context.Audit(organization.Id, "user.invited", $"User invited: {user.Email} ({Role(role)}) – invitation e-mail queued", "user", user.Id);
            return new InvitationResult(user.Id, user.Reference, user.Email, null, null, EmailQueued: true);
        }

        var temporaryPassword = await IssueAsync(user, cancellationToken);
        store.Add(user);

        context.Audit(organization.Id, "user.invited", $"User invited: {user.Email} ({Role(role)})", "user", user.Id);
        return new InvitationResult(user.Id, user.Reference, user.Email, temporaryPassword, user.InvitationExpiresAt!.Value, EmailQueued: false);
    }

    public async Task<string> IssueAsync(User user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var hours = await settings.GetIntAsync(IdentitySettingKeys.InvitationExpiryHours, 24, cancellationToken);
        var temporaryPassword = TemporaryPassword.Generate();
        user.IssueInvitation(hasher.Hash(temporaryPassword), context.Now, TimeSpan.FromHours(Math.Clamp(hours, 1, 72)));
        return temporaryPassword;
    }

    public static void EnsureSeat(Organization organization, UserRole role, OrganizationUsage usage)
    {
        ArgumentNullException.ThrowIfNull(organization);
        ArgumentNullException.ThrowIfNull(usage);
        var (used, allowed) = role == UserRole.OrgAdmin
            ? (usage.OrgAdmins, organization.OrgAdminAllowance)
            : (usage.Analysts, organization.AnalystAllowance);

        if (used >= allowed)
        {
            throw new BusinessRuleException(
                "seat_allowance_reached",
                "Seat allowance reached",
                $"This organization already has {used} of {allowed} {Role(role)} seats in use. Raise the allowance first.");
        }
    }

    public static string Role(UserRole role) => role == UserRole.OrgAdmin ? "Org Admin" : role.ToString();
}

public sealed class CreateUserHandler(IAdminStore store, UserInvitations invitations, AdminContext context)
{
    public Task<InvitationResult> HandleAsync(CreateUserRequest request, CancellationToken cancellationToken) =>
        HandleAsync(request, maxNewUsersPerDay: null, cancellationToken);

    /// <param name="request">The account to create.</param>
    /// <param name="maxNewUsersPerDay">
    /// Org Admin invitations only: at most this many new accounts per organisation in 24 hours, so suspending and
    /// inviting again cannot send unlimited e-mails (security audit 2026-12-14, X-a58b2e37a2). Null for Super Admins.
    /// </param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task<InvitationResult> HandleAsync(CreateUserRequest request, int? maxNewUsersPerDay, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var seats = await store.BeginSeatChangeAsync(request.OrganizationId, cancellationToken);
        var organization = await OrganizationChecks.LoadAsync(store, request.OrganizationId, cancellationToken);
        if (maxNewUsersPerDay is { } limit
            && await store.CountUsersCreatedSinceAsync(organization.Id, context.Now.AddDays(-1), cancellationToken) >= limit)
        {
            throw new BusinessRuleException(
                "invitation_limit_reached",
                "Invitation limit reached",
                $"At most {limit.ToString(System.Globalization.CultureInfo.InvariantCulture)} people can be invited per day. Try again tomorrow, or ask SolvoSky support.");
        }

        var usage = await store.GetUsageAsync(organization.Id, cancellationToken);
        var result = await invitations.InviteAsync(organization, request.Name, request.Email, request.Role, usage, cancellationToken);
        await store.SaveChangesAsync(cancellationToken);
        await seats.CommitAsync(cancellationToken);
        return result;
    }
}

internal static class UserChecks
{
    /// <summary>Organisation users only – Super Admin accounts are managed through the internal process (FR-ADM-USR-03).</summary>
    public static async Task<User> LoadOrganizationUserAsync(IAdminStore store, Guid id, CancellationToken cancellationToken)
    {
        var user = await store.FindUserAsync(id, cancellationToken);
        return user is null || user.OrganizationId is null ? throw new NotFoundException("user") : user;
    }
}

public sealed class UpdateUserHandler(IAdminStore store, AdminContext context)
{
    public async Task HandleAsync(Guid id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await UserChecks.LoadOrganizationUserAsync(store, id, cancellationToken);
        await using var seats = await store.BeginSeatChangeAsync(user.OrganizationId!.Value, cancellationToken);
        var organization = await OrganizationChecks.LoadAsync(store, user.OrganizationId!.Value, cancellationToken);

        if (user.Role != request.Role && user.Status != UserStatus.Disabled)
        {
            UserInvitations.EnsureSeat(organization, request.Role, await store.GetUsageAsync(organization.Id, cancellationToken));
        }

        var oldRole = user.Role;
        user.Rename(request.Name);
        user.ChangeRole(request.Role);
        context.Audit(
            organization.Id,
            "user.updated",
            oldRole == request.Role ? $"User updated: {user.Email}" : $"User updated: {user.Email} – role {UserInvitations.Role(oldRole)} → {UserInvitations.Role(request.Role)}",
            "user",
            user.Id);
        await store.SaveChangesAsync(cancellationToken);
        await seats.CommitAsync(cancellationToken);
    }
}

/// <summary>Suspend (disable, all sessions end) or reactivate an organisation user.</summary>
public sealed class SetUserSuspendedHandler(IAdminStore store, AdminContext context)
{
    public async Task HandleAsync(Guid id, bool suspend, CancellationToken cancellationToken)
    {
        var user = await UserChecks.LoadOrganizationUserAsync(store, id, cancellationToken);
        if (suspend == (user.Status == UserStatus.Disabled))
        {
            return;
        }

        await using var seats = await store.BeginSeatChangeAsync(user.OrganizationId!.Value, cancellationToken);
        if (suspend)
        {
            user.Disable(context.Now);
        }
        else
        {
            var organization = await OrganizationChecks.LoadAsync(store, user.OrganizationId!.Value, cancellationToken);
            UserInvitations.EnsureSeat(organization, user.Role, await store.GetUsageAsync(organization.Id, cancellationToken));
            user.Reactivate();
        }

        context.Audit(user.OrganizationId, suspend ? "user.suspended" : "user.reactivated", $"User {(suspend ? "suspended" : "reactivated")}: {user.Email}", "user", user.Id);
        await store.SaveChangesAsync(cancellationToken);
        await seats.CommitAsync(cancellationToken);
    }
}

/// <summary>
/// Credential resend (FR-AUTH-06c): a new temporary password; the previous one stops working. Only for accounts that
/// have not completed activation – active accounts use password reset (B7).
/// </summary>
public sealed class ResendInvitationHandler(IAdminStore store, UserInvitations invitations, AdminContext context, IEmailOutbox outbox)
{
    public async Task<InvitationResult> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await UserChecks.LoadOrganizationUserAsync(store, id, cancellationToken);
        if (user.Status is not (UserStatus.PendingInvitation or UserStatus.SetupPending))
        {
            throw new BusinessRuleException(
                "invitation_not_possible",
                "Invitation not possible",
                user.Status == UserStatus.Disabled
                    ? "Reactivate the user first."
                    : "This user has already activated the account. Password reset is available from the sign-in page once e-mail is connected.");
        }

        if (outbox.Enabled)
        {
            if (await outbox.CountQueuedSinceAsync(user.Id, context.Now.AddHours(-24), cancellationToken) >= UserInvitations.MaxEmailsPerDay)
            {
                throw new BusinessRuleException(
                    "invitation_rate_limited",
                    "Too many invitations",
                    $"At most {UserInvitations.MaxEmailsPerDay} invitation e-mails can be sent to one user in 24 hours. Try again later.");
            }

            // The old temporary password stops working now; the new one exists only in the new e-mail.
            await outbox.CancelOpenAsync(user.Id, "replaced_by_resend", cancellationToken);
            user.RevokeInvitation();
            outbox.Queue(EmailKind.CredentialResend, user.Id, user.OrganizationId);
            context.Audit(user.OrganizationId, "user.invitation-resent", $"Credentials re-issued by e-mail: {user.Email} (previous temporary password revoked)", "user", user.Id);
            await store.SaveChangesAsync(cancellationToken);
            return new InvitationResult(user.Id, user.Reference, user.Email, null, null, EmailQueued: true);
        }

        var temporaryPassword = await invitations.IssueAsync(user, cancellationToken);
        context.Audit(user.OrganizationId, "user.invitation-resent", $"Credentials re-issued: {user.Email} (previous temporary password revoked)", "user", user.Id);
        await store.SaveChangesAsync(cancellationToken);
        return new InvitationResult(user.Id, user.Reference, user.Email, temporaryPassword, user.InvitationExpiresAt!.Value, EmailQueued: false);
    }
}

// ── Identifiers ───────────────────────────────────────────────────────────────────────────────────────

public sealed record AddIdentifiersRequest(IReadOnlyList<IdentifierInput> Items);

public sealed record AddIdentifiersResult(int Added);

/// <param name="Note">Approval note (optional) or rejection reason (required).</param>
public sealed record ReviewIdentifierRequest(bool Approve, string? Note);

public sealed class AddIdentifiersRequestValidator : AbstractValidator<AddIdentifiersRequest>
{
    public AddIdentifiersRequestValidator()
    {
        RuleFor(x => x.Items).NotEmpty().Must(i => i is null || i.Count <= 1000).WithMessage("Add between 1 and 1,000 identifiers at once.");
        RuleForEach(x => x.Items).ChildRules(i =>
        {
            i.RuleFor(x => x.Type).NotEmpty().SafeText(50);
            i.RuleFor(x => x.Value).NotEmpty().MaximumLength(300);
        });
    }
}

public sealed class ReviewIdentifierRequestValidator : AbstractValidator<ReviewIdentifierRequest>
{
    public ReviewIdentifierRequestValidator()
    {
        RuleFor(x => x.Note).SafeText(Identifier.NoteMaxLength);
        RuleFor(x => x.Note).NotEmpty().When(x => !x.Approve).WithMessage("A reason is required when rejecting.");
    }
}

/// <summary>Adds identifiers to an organisation: verified automatically and scanned at once (see <see cref="IdentifierOnboarding"/>).</summary>
public sealed class AddIdentifiersHandler(IAdminStore store, AdminContext context, IdentifierOnboarding onboarding)
{
    public async Task<AddIdentifiersResult> HandleAsync(Guid organizationId, AddIdentifiersRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var organization = await OrganizationChecks.LoadAsync(store, organizationId, cancellationToken);
        var usage = await store.GetUsageAsync(organizationId, cancellationToken);
        var existing = await store.GetIdentifierKeysAsync(organizationId, cancellationToken);
        var items = await OrganizationChecks.IdentifiersAsync(store, request.Items, existing, organization.IdentifierAllowance - usage.Identifiers, cancellationToken);

        var added = await onboarding.AddAsync(organizationId, items, cancellationToken);

        context.Audit(
            organizationId,
            "identifier.added",
            (items.Count == 1 ? $"Identifier added: {items[0].Value} · {organization.Name}" : $"{items.Count} identifiers added · {organization.Name}")
                + $" ({IdentifierOnboarding.Describe(added)})",
            "organization",
            organizationId);
        await store.SaveChangesAsync(cancellationToken);

        await onboarding.QueueFirstScansAsync(organization, added, cancellationToken);
        return new AddIdentifiersResult(items.Count);
    }
}

/// <summary>
/// Manual ownership review (SRS FR-ADM-IDN-02/03), now only needed for identifiers held because another
/// organisation has the same value, or to reject one: approve with an optional note, reject with a reason.
/// Approving queues the first scans like adding does.
/// </summary>
public sealed class ReviewIdentifierHandler(IAdminStore store, AdminContext context, IdentifierOnboarding onboarding)
{
    public async Task HandleAsync(Guid id, ReviewIdentifierRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var identifier = await store.FindIdentifierAsync(id, cancellationToken) ?? throw new NotFoundException("identifier");
        if (request.Approve)
        {
            identifier.Approve(context.ActorId, context.Now, request.Note);
        }
        else
        {
            identifier.Reject(context.ActorId, context.Now, request.Note!);
        }

        context.Audit(
            identifier.OrganizationId,
            request.Approve ? "identifier.verified" : "identifier.rejected",
            $"Identifier {(request.Approve ? "verified" : "rejected")}: {identifier.Value}{(string.IsNullOrWhiteSpace(request.Note) ? string.Empty : " – " + request.Note.Trim())}",
            "identifier",
            identifier.Id);
        await store.SaveChangesAsync(cancellationToken);

        if (request.Approve)
        {
            var organization = await OrganizationChecks.LoadAsync(store, identifier.OrganizationId, cancellationToken);
            await onboarding.QueueFirstScansAsync(organization, [identifier], cancellationToken);
        }
    }
}

/// <summary>
/// Removes an identifier from the organisation's scope. <c>withResults</c> = false: only the identifier – it is no
/// longer scanned, and everything already found stays in the tool. <c>withResults</c> = true: the identifier and every
/// result found for it are deleted for good (assets, findings and their history). Both are audited.
/// </summary>
public sealed class RemoveIdentifierHandler(IAdminStore store, AdminContext context)
{
    public async Task HandleAsync(Guid id, bool withResults, CancellationToken cancellationToken)
    {
        var identifier = await store.FindIdentifierAsync(id, cancellationToken) ?? throw new NotFoundException("identifier");
        if (withResults)
        {
            await store.RemoveWithResultsAsync(
                identifier,
                findings => context.Audit(identifier.OrganizationId, "identifier.removed-with-data",
                    $"Identifier and its data removed: {identifier.Value} ({findings} finding{(findings == 1 ? string.Empty : "s")} deleted)", "identifier", identifier.Id),
                cancellationToken);
            return;
        }

        store.Remove(identifier);
        context.Audit(identifier.OrganizationId, "identifier.removed", $"Identifier removed (data kept): {identifier.Value}", "identifier", identifier.Id);
        await store.SaveChangesAsync(cancellationToken);
    }
}

// ── Takedowns ─────────────────────────────────────────────────────────────────────────────────────────

public sealed record FileTakedownRequest(Guid OrganizationId, string Title, string Vector, string TargetUrl, TakedownPriority Priority, DateOnly DueOn);

public sealed record FileTakedownResult(Guid Id, string Reference);

public sealed record UpdateTakedownRequest(TakedownStatus Status, string? Note);

public sealed class FileTakedownRequestValidator : AbstractValidator<FileTakedownRequest>
{
    public FileTakedownRequestValidator()
    {
        RuleFor(x => x.OrganizationId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().SafeText(Takedown.TitleMaxLength);
        RuleFor(x => x.Vector).NotEmpty().SafeText(Takedown.VectorMaxLength);
        RuleFor(x => x.TargetUrl)
            .NotEmpty()
            .MaximumLength(Takedown.TargetMaxLength)
            .Must(u => Uri.TryCreate(u, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
            .WithMessage("Enter the full http(s) link of the target.");
        RuleFor(x => x.Priority).IsInEnum();
    }
}

public sealed class UpdateTakedownRequestValidator : AbstractValidator<UpdateTakedownRequest>
{
    public UpdateTakedownRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Note).MaximumLength(Takedown.NoteMaxLength);
    }
}

/// <summary>Files a takedown on behalf of an organisation (e.g. under its Power of Attorney).</summary>
public sealed class FileTakedownHandler(IAdminStore store, AdminContext context)
{
    public async Task<FileTakedownResult> HandleAsync(FileTakedownRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var organization = await OrganizationChecks.LoadAsync(store, request.OrganizationId, cancellationToken);
        if (request.DueOn < context.Today)
        {
            throw new BusinessRuleException("invalid_date", "Invalid date", "The due date cannot be in the past.");
        }

        var reference = await store.NextReferenceAsync(ReferenceKind.Takedown, context.Today.Year, cancellationToken);
        var takedown = Takedown.File(organization.Id, reference, request.Title, request.Vector, request.TargetUrl, request.Priority, context.Today, request.DueOn);
        store.Add(takedown);
        context.Audit(organization.Id, "takedown.filed", $"Takedown filed: {reference} ({takedown.Title}) · {organization.Name}", "takedown", takedown.Id);
        await store.SaveChangesAsync(cancellationToken);
        return new FileTakedownResult(takedown.Id, reference);
    }
}

public sealed class UpdateTakedownHandler(IAdminStore store, AdminContext context)
{
    public async Task HandleAsync(Guid id, UpdateTakedownRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var takedown = await store.FindTakedownAsync(id, cancellationToken) ?? throw new NotFoundException("takedown");
        var before = takedown.Status;
        takedown.ChangeStatus(request.Status, request.Note, context.Now);
        context.Audit(
            takedown.OrganizationId,
            "takedown.updated",
            before == request.Status ? $"Takedown {takedown.Reference}: note added" : $"Takedown {takedown.Reference}: {before} → {request.Status}",
            "takedown",
            takedown.Id);
        await store.SaveChangesAsync(cancellationToken);
    }
}