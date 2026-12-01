using FluentValidation;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Notifications;

namespace SolvoSky.Easm.Application.Workspace;

// Team management for Org Admins in the customer workspace (Login & User Management spec 2.2, FR-AUTH-12/14).
// The organisation always comes from the token; an Org Admin invites and manages Analysts of their own organisation
// only. Org Admin accounts (including their own) are managed by SolvoSky in the CPanel (threat T20).
// The actions reuse the CPanel use cases, so seats, invitation e-mails, resend limits and audit behave the same.

/// <summary>A member of the signed-in user's organisation, as Org Admins see it.</summary>
public sealed record TeamMemberDto(
    Guid Id,
    string Name,
    string Email,
    UserRole Role,
    UserStatus Status,
    DateTimeOffset? InvitationSentAt,
    DateTimeOffset? InvitationExpiresAt,
    int InvitationCount,
    DateTimeOffset? LastSignInAt,
    bool MfaEnabled,
    DateTimeOffset CreatedAt,
    EmailStatus? InvitationEmailStatus,
    string? InvitationEmailError,
    bool IsSelf,
    bool CanManage);

public sealed class TeamListQuery : PagedQuery
{
    public UserRole? Role { get; init; }

    public UserStatus? Status { get; init; }
}

public sealed class TeamListQueryValidator : PagedQueryValidator<TeamListQuery>
{
    public TeamListQueryValidator()
    {
        RuleFor(x => x.Role).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
    }
}

/// <summary>Invitation of an Analyst. Role and organisation are never taken from the request.</summary>
public sealed record InviteAnalystRequest(string Name, string Email);

public sealed class InviteAnalystRequestValidator : AbstractValidator<InviteAnalystRequest>
{
    public InviteAnalystRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().SafeText(User.DisplayNameMaxLength);
        RuleFor(x => x.Email).NotEmpty().Must(e => EmailAddress.TryCreate(e, out _)).WithMessage("Enter a valid email address.");
    }
}

public sealed record RenameTeamMemberRequest(string Name);

public sealed class RenameTeamMemberRequestValidator : AbstractValidator<RenameTeamMemberRequest>
{
    public RenameTeamMemberRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().SafeText(User.DisplayNameMaxLength);
    }
}

/// <summary>Loads a member the current Org Admin may manage: an Analyst of the same organisation, never themselves.</summary>
public sealed class TeamGuard(WorkspaceContext context, IAdminStore store)
{
    public static bool CanManage(UserRole role, bool isSelf) => role == UserRole.Analyst && !isSelf;

    public async Task<User> LoadManagedAnalystAsync(Guid id, CancellationToken cancellationToken)
    {
        var organizationId = context.RequireOrganizationId();
        var user = await store.FindUserAsync(id, cancellationToken);

        // Another organisation's user is "not found", never "forbidden" – its existence is not revealed (SEC-AZ-07).
        if (user is null || user.OrganizationId != organizationId)
        {
            throw new NotFoundException("user");
        }

        if (!CanManage(user.Role, user.Id == context.UserId))
        {
            throw new ForbiddenException(
                "analysts_only",
                "You can manage Analysts of your organisation. Org Admin accounts are managed by SolvoSky support.");
        }

        return user;
    }
}

public sealed class ListTeamHandler(WorkspaceContext context, IAdminQueries queries)
{
    public async Task<PagedResult<TeamMemberDto>> HandleAsync(TeamListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var organizationId = context.RequireOrganizationId();
        var self = context.UserId;

        var page = await queries.ListUsersAsync(
            new UserListQuery
            {
                OrganizationId = organizationId,
                Role = query.Role,
                Status = query.Status,
                Search = query.Search,
                Sort = query.Sort,
                Page = query.Page,
                PageSize = query.PageSize,
            },
            cancellationToken);

        return new PagedResult<TeamMemberDto>(
            page.Items.Select(u => new TeamMemberDto(
                u.Id,
                u.Name,
                u.Email,
                u.Role,
                u.Status,
                u.InvitationSentAt,
                u.InvitationExpiresAt,
                u.InvitationCount,
                u.LastSignInAt,
                u.MfaEnabled,
                u.CreatedAt,
                u.InvitationEmailStatus,
                u.InvitationEmailError,
                u.Id == self,
                TeamGuard.CanManage(u.Role, u.Id == self))).ToList(),
            page.Page,
            page.PageSize,
            page.TotalCount);
    }
}

public sealed class InviteAnalystHandler(WorkspaceContext context, CreateUserHandler createUser)
{
    public Task<InvitationResult> HandleAsync(InviteAnalystRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return createUser.HandleAsync(
            new CreateUserRequest(context.RequireOrganizationId(), request.Name, request.Email, UserRole.Analyst),
            cancellationToken);
    }
}

public sealed class RenameTeamMemberHandler(TeamGuard guard, UpdateUserHandler updateUser)
{
    public async Task HandleAsync(Guid id, RenameTeamMemberRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await guard.LoadManagedAnalystAsync(id, cancellationToken);
        await updateUser.HandleAsync(user.Id, new UpdateUserRequest(request.Name, UserRole.Analyst), cancellationToken);
    }
}

public sealed class ResendTeamInvitationHandler(TeamGuard guard, ResendInvitationHandler resend)
{
    public async Task<InvitationResult> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await guard.LoadManagedAnalystAsync(id, cancellationToken);
        return await resend.HandleAsync(user.Id, cancellationToken);
    }
}

public sealed class SetTeamMemberSuspendedHandler(TeamGuard guard, SetUserSuspendedHandler suspendUser)
{
    public async Task HandleAsync(Guid id, bool suspend, CancellationToken cancellationToken)
    {
        var user = await guard.LoadManagedAnalystAsync(id, cancellationToken);
        await suspendUser.HandleAsync(user.Id, suspend, cancellationToken);
    }
}

public sealed class ResetTeamMemberMfaHandler(TeamGuard guard, ResetUserMfaHandler resetMfa)
{
    public async Task HandleAsync(Guid id, StepUpProof proof, CancellationToken cancellationToken)
    {
        var user = await guard.LoadManagedAnalystAsync(id, cancellationToken);
        await resetMfa.HandleAsync(user.Id, proof, cancellationToken);
    }
}