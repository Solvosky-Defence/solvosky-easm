using System.Security.Cryptography;

using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Identity;

/// <summary>Fixed platform roles (SRS 2.1). What a role may do is data (permissions), not code (ADR 0002).</summary>
public enum UserRole
{
    SuperAdmin,
    OrgAdmin,
    Analyst,
}

/// <summary>Account lifecycle (SRS FR-AUTH-13, Login & User Management spec 2.3).</summary>
public enum UserStatus
{
    /// <summary>Invited; a valid temporary password can start activation. No access to anything else.</summary>
    PendingInvitation,

    /// <summary>Temporary password used; restricted activation session (set password, enrol MFA) only.</summary>
    SetupPending,

    /// <summary>Password and MFA set; normal sign-in allowed.</summary>
    Active,

    /// <summary>Sign-in denied, sessions revoked.</summary>
    Disabled,
}

/// <summary>
/// A person who can sign in. Super Admins belong to no organisation; Org Admins and Analysts belong to exactly one
/// (SRS FR-ROLE-01/02). Secrets are never stored in readable form: password and temporary password are hashed,
/// the MFA secret is encrypted (Phase B stage 2).
/// </summary>
public sealed class User : Entity
{
    public const int DisplayNameMaxLength = 100;
    public const int ReferenceMaxLength = 20;

    private User()
    {
    }

    private User(EmailAddress email, string displayName, UserRole role, Guid? organizationId)
    {
        Email = email.Value;
        DisplayName = NormaliseDisplayName(displayName);
        Role = role;
        OrganizationId = organizationId;
        Status = UserStatus.PendingInvitation;
        SecurityStamp = NewSecurityStamp();
    }

    /// <summary>Human-friendly reference shown in the CPanel, e.g. UR-2026-01 (organisation users).</summary>
    public string? Reference { get; private set; }

    /// <summary>Normalised (lower-case) email; unique on the platform.</summary>
    public string Email { get; private set; } = string.Empty;

    public string DisplayName { get; private set; } = string.Empty;

    public UserRole Role { get; private set; }

    /// <summary>Null only for Super Admins (enforced by a database check constraint).</summary>
    public Guid? OrganizationId { get; private set; }

    public UserStatus Status { get; private set; }

    /// <summary>Hash of the permanent password; null until activation sets it.</summary>
    public string? PasswordHash { get; private set; }

    public DateTimeOffset? PasswordChangedAt { get; private set; }

    /// <summary>
    /// Last "Forgot password" reset by e-mail. For <see cref="MfaRecoveryCooldown"/> afterwards the authenticator cannot
    /// also be reset by e-mail, so control of the mailbox alone never replaces both sign-in factors.
    /// </summary>
    public DateTimeOffset? PasswordResetAt { get; private set; }

    /// <summary>Random value changed on every security-relevant change; sessions carrying an old stamp are invalid.</summary>
    public string SecurityStamp { get; private set; } = string.Empty;

    /// <summary>Hash of the single current temporary password. A new invitation replaces it (old one stops working).</summary>
    public string? InvitationPasswordHash { get; private set; }

    public DateTimeOffset? InvitationExpiresAt { get; private set; }

    public DateTimeOffset? InvitationSentAt { get; private set; }

    public int InvitationCount { get; private set; }

    /// <summary>TOTP secret encrypted with Data Protection; null until MFA is enrolled.</summary>
    public string? MfaSecretProtected { get; private set; }

    public DateTimeOffset? MfaEnabledAt { get; private set; }

    /// <summary>
    /// Set when the authenticator was removed by "Lost your authenticator?" and the new one is not confirmed yet. Only
    /// the step issued after the e-mailed code may set up the new authenticator – never a plain password sign-in.
    /// </summary>
    public DateTimeOffset? MfaResetAt { get; private set; }

    /// <summary>Last accepted TOTP time step – a code for this or an earlier step is rejected (replay protection).</summary>
    public long? LastTotpTimeStep { get; private set; }

    /// <summary>Consecutive failed sign-in attempts for this account (throttling, SEC-AUTH-03).</summary>
    public int FailedSignInCount { get; private set; }

    /// <summary>Temporary block after too many failures. Never permanent.</summary>
    public DateTimeOffset? SignInBlockedUntil { get; private set; }

    public DateTimeOffset? LastSignInAt { get; private set; }

    public DateTimeOffset? DisabledAt { get; private set; }

    public bool IsSuperAdmin => Role == UserRole.SuperAdmin;

    /// <summary>Creates a Super Admin account waiting for activation (internal, controlled process only – SEC-AUTH-11).</summary>
    public static User InviteSuperAdmin(EmailAddress email, string displayName)
    {
        ArgumentNullException.ThrowIfNull(email);
        return new User(email, displayName, UserRole.SuperAdmin, organizationId: null);
    }

    /// <summary>Creates an Org Admin or Analyst of <paramref name="organizationId"/> waiting for activation.</summary>
    public static User InviteOrganizationUser(EmailAddress email, string displayName, UserRole role, Guid organizationId)
    {
        ArgumentNullException.ThrowIfNull(email);
        if (role == UserRole.SuperAdmin)
        {
            throw new ArgumentException("Super Admins do not belong to an organisation.", nameof(role));
        }

        if (organizationId == Guid.Empty)
        {
            throw new ArgumentException("An organisation is required.", nameof(organizationId));
        }

        return new User(email, displayName, role, organizationId);
    }

    /// <summary>
    /// Issues a (new) temporary password. Any previous temporary password and any activation session stop working,
    /// because the hash is replaced and the security stamp changes (spec 2.3: resend invalidates previous credentials).
    /// </summary>
    public void IssueInvitation(string temporaryPasswordHash, DateTimeOffset now, TimeSpan lifetime)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(temporaryPasswordHash);
        if (lifetime <= TimeSpan.Zero || lifetime > TimeSpan.FromDays(7))
        {
            throw new ArgumentOutOfRangeException(nameof(lifetime), "Invitation lifetime must be between 1 second and 7 days.");
        }

        if (Status is UserStatus.Active or UserStatus.Disabled)
        {
            throw new InvalidOperationException("Invitations can only be issued to users who have not completed activation.");
        }

        InvitationPasswordHash = temporaryPasswordHash;
        InvitationSentAt = now;
        InvitationExpiresAt = now.Add(lifetime);
        InvitationCount++;
        Status = UserStatus.PendingInvitation;
        RotateSecurityStamp();
    }

    /// <summary>
    /// Withdraws the current temporary password at once (credential resend by e-mail): the old password stops working
    /// before the new e-mail is delivered, and any unfinished activation step dies with the security stamp.
    /// </summary>
    public void RevokeInvitation()
    {
        if (Status is UserStatus.Active or UserStatus.Disabled)
        {
            throw new InvalidOperationException("Only users who have not completed activation have an invitation.");
        }

        InvitationPasswordHash = null;
        InvitationExpiresAt = null;
        Status = UserStatus.PendingInvitation;
        RotateSecurityStamp();
    }

    /// <summary>
    /// True while a temporary password exists and has not expired. It stays usable during activation until the person
    /// has chosen their own password, so an interrupted first sign-in (closed tab, reload) does not lock them out.
    /// </summary>
    public bool HasValidInvitation(DateTimeOffset now) =>
        AwaitsOwnPassword
        && InvitationPasswordHash is not null
        && InvitationExpiresAt is { } expires
        && now < expires;

    public void AssignReference(string reference)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);
        if (Reference is not null)
        {
            throw new InvalidOperationException("The reference is already set.");
        }

        Reference = reference.Length <= ReferenceMaxLength ? reference : throw new ArgumentException("Reference too long.", nameof(reference));
    }

    public void Rename(string displayName) => DisplayName = NormaliseDisplayName(displayName);

    /// <summary>Changes between Org Admin and Analyst. Sessions are invalidated so the new rights apply at once.</summary>
    public void ChangeRole(UserRole role)
    {
        if (IsSuperAdmin || role == UserRole.SuperAdmin)
        {
            throw new InvalidOperationException("Super Admin roles are not changed here.");
        }

        if (Role == role)
        {
            return;
        }

        Role = role;
        RotateSecurityStamp();
    }

    /// <summary>
    /// Lifts a suspension (Disabled). Accounts that had completed activation become Active again; others need a new
    /// invitation, because the old temporary password was cleared when they were disabled.
    /// </summary>
    public void Reactivate()
    {
        if (Status != UserStatus.Disabled)
        {
            return;
        }

        Status = PasswordHash is not null ? UserStatus.Active : UserStatus.PendingInvitation;
        DisabledAt = null;
        FailedSignInCount = 0;
        SignInBlockedUntil = null;
        RotateSecurityStamp();
    }

    /// <summary>Blocks sign-in and invalidates every session (SEC-AUTH-08).</summary>
    public void Disable(DateTimeOffset now)
    {
        Status = UserStatus.Disabled;
        DisabledAt = now;
        InvitationPasswordHash = null;
        InvitationExpiresAt = null;
        RotateSecurityStamp();
    }

    // ── Sign-in throttling (SEC-AUTH-03): temporary block only, never a permanent lockout ─────────────

    public const int MaxFailedSignIns = 5;

    public static readonly TimeSpan SignInBlockDuration = TimeSpan.FromMinutes(15);

    public bool IsSignInBlocked(DateTimeOffset now) => SignInBlockedUntil is { } until && now < until;

    /// <summary>Counts a wrong password, temporary password, TOTP or recovery code. The 5th failure blocks for 15 minutes.</summary>
    public void RegisterFailedSignIn(DateTimeOffset now)
    {
        FailedSignInCount++;
        if (FailedSignInCount >= MaxFailedSignIns)
        {
            SignInBlockedUntil = now.Add(SignInBlockDuration);
            FailedSignInCount = 0;
        }
    }

    public void RecordSuccessfulSignIn(DateTimeOffset now)
    {
        FailedSignInCount = 0;
        SignInBlockedUntil = null;
        LastSignInAt = now;
    }

    // ── Activation (FR-AUTH-13): temporary password → own password → MFA → Active ─────────────────────

    /// <summary>Invited, or in activation but no own password chosen yet: the temporary password is the sign-in secret.</summary>
    public bool AwaitsOwnPassword =>
        Status == UserStatus.PendingInvitation || (Status == UserStatus.SetupPending && PasswordHash is null);

    /// <summary>
    /// The temporary password was accepted and activation (re)starts. Rotating the security stamp invalidates any step
    /// token from an earlier, unfinished attempt. The temporary password itself is consumed by <see cref="SetPassword"/>.
    /// </summary>
    public void StartActivation()
    {
        if (!AwaitsOwnPassword)
        {
            throw new InvalidOperationException("Activation can only start before the user has chosen a password.");
        }

        Status = UserStatus.SetupPending;
        RotateSecurityStamp();
    }

    /// <summary>Sets the permanent password (activation or later password change). Invalidates other sessions.</summary>
    public void SetPassword(string passwordHash, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        if (Status is not (UserStatus.SetupPending or UserStatus.Active))
        {
            throw new InvalidOperationException("A password can only be set during activation or by an active user.");
        }

        PasswordHash = passwordHash;
        PasswordChangedAt = now;
        InvitationPasswordHash = null; // the temporary password is consumed here and can never be used again
        InvitationExpiresAt = null;
        RotateSecurityStamp();
    }

    /// <summary>
    /// "Forgot password" (FR-AUTH-07): new password for an active account. Every session and step token ends (new
    /// security stamp) and a temporary sign-in block is lifted, because the reset proved control of the mailbox.
    /// The authenticator stays as it is – the next sign-in still needs the TOTP code (threat T22).
    /// </summary>
    public void ResetPassword(string passwordHash, DateTimeOffset now)
    {
        if (Status != UserStatus.Active)
        {
            throw new InvalidOperationException("Only active accounts can reset their password.");
        }

        SetPassword(passwordHash, now);
        PasswordResetAt = now;
        FailedSignInCount = 0;
        SignInBlockedUntil = null;
    }

    /// <summary>How long after an e-mail password reset the authenticator cannot also be reset by e-mail.</summary>
    public static readonly TimeSpan MfaRecoveryCooldown = TimeSpan.FromDays(7);

    /// <summary>True while a recent e-mail password reset blocks the e-mail reset of the authenticator.</summary>
    public bool IsInMfaRecoveryCooldown(DateTimeOffset now) => PasswordResetAt is { } resetAt && now < resetAt.Add(MfaRecoveryCooldown);

    /// <summary>Replaces the hash after a successful sign-in when hashing parameters were upgraded (same password).</summary>
    public void UpgradePasswordHash(string passwordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        PasswordHash = passwordHash;
    }

    /// <summary>The authenticator app is set up and confirmed.</summary>
    public bool HasMfa => MfaEnabledAt is not null && MfaSecretProtected is not null;

    /// <summary>The authenticator was reset by e-mail and the new one is not confirmed yet (see <see cref="MfaResetAt"/>).</summary>
    public bool AwaitsNewAuthenticator => Status == UserStatus.Active && MfaResetAt is not null && MfaEnabledAt is null;

    /// <summary>
    /// May set up an authenticator: during activation after the own password was chosen, or as an Active user without
    /// MFA (activated while MFA was switched off in Development) once MFA is required again.
    /// </summary>
    public bool CanEnrolMfa =>
        PasswordHash is not null
        && (Status == UserStatus.SetupPending || (Status == UserStatus.Active && MfaEnabledAt is null));

    /// <summary>Stores a new (encrypted) TOTP secret that becomes active only after a valid code is confirmed.</summary>
    public void BeginMfaEnrolment(string protectedSecret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedSecret);
        if (!CanEnrolMfa)
        {
            throw new InvalidOperationException("MFA enrolment requires a set password and no confirmed authenticator.");
        }

        MfaSecretProtected = protectedSecret;
        MfaEnabledAt = null;
        LastTotpTimeStep = null;
    }

    /// <summary>
    /// The same authenticator secret, encrypted again with the current Data Protection key (key rotation,
    /// SEC-DATA-04). Nothing else changes: the authenticator app keeps working and sessions stay valid.
    /// </summary>
    public void ReprotectMfaSecret(string protectedSecret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedSecret);
        if (!HasMfa)
        {
            throw new InvalidOperationException("Only an existing authenticator secret can be encrypted again.");
        }

        MfaSecretProtected = protectedSecret;
    }

    /// <summary>A valid code for the new secret was entered: MFA is on and the account becomes (or stays) Active.</summary>
    public void CompleteActivation(long acceptedTimeStep, DateTimeOffset now)
    {
        if (!CanEnrolMfa || MfaSecretProtected is null)
        {
            throw new InvalidOperationException("Activation cannot be completed before the password and MFA secret are set.");
        }

        MfaEnabledAt = now;
        MfaResetAt = null;
        LastTotpTimeStep = acceptedTimeStep;
        Status = UserStatus.Active;
        RotateSecurityStamp();
    }

    /// <summary>
    /// Development only (Auth:RequireMfa = false, refused at start-up elsewhere): activation finishes after the own
    /// password. The user is asked to set up the authenticator at the next sign-in once MFA is required.
    /// </summary>
    public void ActivateWithoutMfa()
    {
        if (Status != UserStatus.SetupPending || PasswordHash is null)
        {
            throw new InvalidOperationException("Activation cannot be completed before the password is set.");
        }

        MfaSecretProtected = null;
        MfaEnabledAt = null;
        MfaResetAt = null;
        LastTotpTimeStep = null;
        Status = UserStatus.Active;
        RotateSecurityStamp();
    }

    /// <summary>
    /// Lost authenticator (FR-AUTH-09, threat T23): the TOTP secret is removed after the user proved control of their
    /// e-mail with a one-time code. Every session ends. The new authenticator can only be set up with the step issued
    /// after that code (<see cref="AwaitsNewAuthenticator"/>); a later password sign-in must prove the e-mail again.
    /// For active accounts that have an authenticator, or whose earlier reset was not finished; the caller deletes
    /// the old recovery codes.
    /// </summary>
    public void ResetMfa(DateTimeOffset now)
    {
        if (Status != UserStatus.Active || !(HasMfa || AwaitsNewAuthenticator))
        {
            throw new InvalidOperationException("Only active accounts with an authenticator can have it reset.");
        }

        MfaSecretProtected = null;
        MfaEnabledAt = null;
        MfaResetAt = now;
        LastTotpTimeStep = null;
        RotateSecurityStamp();
    }

    /// <summary>Replay protection: a TOTP time step is accepted at most once and never an older one.</summary>
    public bool TryAcceptTotpStep(long timeStep)
    {
        if (LastTotpTimeStep is { } last && timeStep <= last)
        {
            return false;
        }

        LastTotpTimeStep = timeStep;
        return true;
    }

    public void RotateSecurityStamp() => SecurityStamp = NewSecurityStamp();

    private static string NewSecurityStamp() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    private static string NormaliseDisplayName(string displayName)
    {
        var value = displayName?.Trim() ?? string.Empty;
        if (value.Length is 0 or > DisplayNameMaxLength || value.Any(char.IsControl))
        {
            throw new ArgumentException($"Display name must be 1–{DisplayNameMaxLength} characters without control characters.", nameof(displayName));
        }

        return value;
    }
}