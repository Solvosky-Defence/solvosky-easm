using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

using Asp.Versioning;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

using SolvoSky.Easm.Api.Common;
using SolvoSky.Easm.Api.Configuration;
using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Domain.Identity;

namespace SolvoSky.Easm.Api.Controllers;

/// <summary>
/// Sign-in, activation and session endpoints (Login & User Management spec v1.0, SRS FR-AUTH).
/// Sign-in endpoints are anonymous one by one (never the whole controller, so nothing becomes public by accident);
/// they are protected by CAPTCHA, the "auth" rate limit (per IP), per-account throttling,
/// generic errors and short-lived encrypted step tokens. Tokens: access token in the response body (kept in memory
/// by the SPA), refresh token in an httpOnly cookie, CSRF double-submit for cookie-based calls.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth")]
[AuthRateLimit]
public sealed class AuthController(IOptions<CorsSettings> cors) : ApiControllerBase
{
    public const string RefreshCookie = "__Secure-ssd_rt";
    public const string CsrfCookie = "ssd_csrf";
    public const string CsrfHeader = "X-CSRF-Token";
    private const string RefreshCookiePath = "/api/v1/auth";

    /// <summary>Customer portal sign-in, step 1 (Org Admin, Analyst).</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EndpointSummary("Customer sign-in: email + password + CAPTCHA")]
    [ProducesResponseType<SignInResponse>(StatusCodes.Status200OK)]
    public async Task<SignInResponse> Login(
        [FromBody] PasswordSignInRequest request,
        [FromServices] PasswordSignInHandler handler,
        CancellationToken cancellationToken) =>
        ToResponse(await handler.HandleAsync(
            new PasswordSignInCommand(request.Email, request.Password, request.CaptchaToken, LoginSurface.Customer, Client()),
            cancellationToken));

    /// <summary>CPanel sign-in, step 1 (Super Admin only).</summary>
    [HttpPost("admin/login")]
    [AllowAnonymous]
    [EndpointSummary("CPanel sign-in: admin email + password + CAPTCHA")]
    [ProducesResponseType<SignInResponse>(StatusCodes.Status200OK)]
    public async Task<SignInResponse> AdminLogin(
        [FromBody] PasswordSignInRequest request,
        [FromServices] PasswordSignInHandler handler,
        CancellationToken cancellationToken) =>
        ToResponse(await handler.HandleAsync(
            new PasswordSignInCommand(request.Email, request.Password, request.CaptchaToken, LoginSurface.CPanel, Client()),
            cancellationToken));

    /// <summary>Sign-in step 2: 6-digit authenticator code or a recovery code.</summary>
    [HttpPost("mfa/verify")]
    [AllowAnonymous]
    [EndpointSummary("Verify the authenticator (TOTP) or recovery code")]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    public async Task<SessionResponse> VerifyMfa(
        [FromBody] MfaVerifyRequest request,
        [FromServices] MfaSignInHandler handler,
        CancellationToken cancellationToken) =>
        WriteSession(await handler.HandleAsync(
            new MfaSignInCommand(request.StepToken, request.Code, request.RecoveryCode, Client()), cancellationToken));

    /// <summary>
    /// "Lost your authenticator?" step 1: after the password was accepted, sends a one-time code to the account's
    /// e-mail (customer accounts; at most 3 per hour). Also used to send a new code.
    /// </summary>
    [HttpPost("mfa/lost")]
    [AllowAnonymous]
    [EndpointSummary("Lost authenticator: e-mail a one-time code")]
    [ProducesResponseType<LostAuthenticatorChallenge>(StatusCodes.Status200OK)]
    public Task<LostAuthenticatorChallenge> RequestLostAuthenticatorCode(
        [FromBody] StepRequest request,
        [FromServices] RequestLostAuthenticatorCodeHandler handler,
        CancellationToken cancellationToken) =>
        handler.HandleAsync(request.StepToken, cancellationToken);

    /// <summary>"Lost your authenticator?" step 2: the e-mailed code; continues with setting up a new authenticator.</summary>
    [HttpPost("mfa/lost/verify")]
    [AllowAnonymous]
    [EndpointSummary("Lost authenticator: verify the e-mailed code, then set up a new authenticator")]
    [ProducesResponseType<SignInResponse>(StatusCodes.Status200OK)]
    public async Task<SignInResponse> VerifyLostAuthenticatorCode(
        [FromBody] MfaConfirmRequest request,
        [FromServices] VerifyLostAuthenticatorCodeHandler handler,
        CancellationToken cancellationToken) =>
        ToResponse(SignInOutcome.Continue(await handler.HandleAsync(
            new VerifyLostAuthenticatorCodeCommand(request.StepToken, request.Code), cancellationToken)));

    /// <summary>Activation: set the permanent password (restricted activation session).</summary>
    [HttpPost("activation/password")]
    [AllowAnonymous]
    [EndpointSummary("Activation: choose a permanent password")]
    [ProducesResponseType<SignInResponse>(StatusCodes.Status200OK)]
    public async Task<SignInResponse> SetPassword(
        [FromBody] SetPasswordRequest request,
        [FromServices] SetInitialPasswordHandler handler,
        CancellationToken cancellationToken) =>
        ToResponse(await handler.HandleAsync(new SetInitialPasswordCommand(request.StepToken, request.NewPassword, Client()), cancellationToken));

    /// <summary>Activation: get a new authenticator secret (QR code URI and manual key).</summary>
    [HttpPost("activation/mfa/setup")]
    [AllowAnonymous]
    [EndpointSummary("Activation: start authenticator enrolment")]
    [ProducesResponseType<MfaEnrolment>(StatusCodes.Status200OK)]
    public Task<MfaEnrolment> BeginMfa(
        [FromBody] StepRequest request,
        [FromServices] BeginMfaEnrolmentHandler handler,
        CancellationToken cancellationToken) =>
        handler.HandleAsync(request.StepToken, cancellationToken);

    /// <summary>Activation: confirm the first code. Activates the account and signs in (recovery codes returned once).</summary>
    [HttpPost("activation/mfa/confirm")]
    [AllowAnonymous]
    [EndpointSummary("Activation: confirm the authenticator code")]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    public async Task<SessionResponse> ConfirmMfa(
        [FromBody] MfaConfirmRequest request,
        [FromServices] ConfirmMfaEnrolmentHandler handler,
        CancellationToken cancellationToken) =>
        WriteSession(await handler.HandleAsync(
            new ConfirmMfaEnrolmentCommand(request.StepToken, request.Code, Client()), cancellationToken));

    /// <summary>
    /// "Forgot password": e-mails a single-use reset link to an active customer account. Always 202 with the same body,
    /// whether or not the address exists (no account enumeration).
    /// </summary>
    [HttpPost("password/forgot")]
    [AllowAnonymous]
    [EndpointSummary("Request a password reset link (CAPTCHA)")]
    [ProducesResponseType<MessageResponse>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequest request,
        [FromServices] ForgotPasswordHandler handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ForgotPasswordCommand(request.Email, request.CaptchaToken, Client()), cancellationToken);
        return Accepted(new MessageResponse(
            "If an active account uses this address, we have sent a link to reset the password. The link is valid for 30 minutes."));
    }

    /// <summary>Sets a new password with the token from the reset link. Ends every session; does not sign in.</summary>
    [HttpPost("password/reset")]
    [AllowAnonymous]
    [EndpointSummary("Reset the password with the e-mailed link")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequest request,
        [FromServices] ResetPasswordHandler handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ResetPasswordCommand(request.Token, request.NewPassword, Client()), cancellationToken);
        return NoContent();
    }

    /// <summary>New access token from the refresh cookie (rotated). Requires the CSRF header.</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [SessionRateLimit]
    [EndpointSummary("Refresh the session (cookie + X-CSRF-Token)")]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh([FromServices] RefreshSessionHandler handler, CancellationToken cancellationToken)
    {
        if (!IsCookieRequestTrusted())
        {
            ClearCookies();
            throw AuthenticationFailedException.SessionEnded();
        }

        try
        {
            var session = await handler.HandleAsync(new RefreshSessionCommand(Request.Cookies[RefreshCookie]), cancellationToken);
            return Ok(WriteSession(session));
        }
        catch (AuthenticationFailedException)
        {
            ClearCookies();
            throw;
        }
    }

    /// <summary>Signs out: revokes the session of the refresh cookie and the access token, clears cookies.</summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [SessionRateLimit]
    [EndpointSummary("Sign out")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(
        [FromServices] SignOutHandler signOut,
        [FromServices] IAuthStore store,
        CancellationToken cancellationToken)
    {
        if (IsCookieRequestTrusted() && Request.Cookies[RefreshCookie] is { Length: > 0 and <= 128 } refresh
            && await store.FindRefreshTokenAsync(SecureTokens.Hash(refresh), cancellationToken) is { } token)
        {
            await signOut.HandleAsync(token.SessionId, cancellationToken);
        }

        ClearCookies();
        return NoContent();
    }

    /// <summary>The signed-in session (used by the SPA after a reload).</summary>
    [HttpGet("session")]
    [SessionRateLimit]
    // No [AllowAnonymous]: the default policy requires a valid access token with an active session.
    [EndpointSummary("Current session")]
    [ProducesResponseType<CurrentSessionResponse>(StatusCodes.Status200OK)]
    public CurrentSessionResponse CurrentSession()
    {
        var user = HttpContext.User;
        return new CurrentSessionResponse(
            Guid.Parse(user.FindFirstValue(AppClaims.UserId)!),
            user.FindFirstValue(AppClaims.Role)!,
            Guid.TryParse(user.FindFirstValue(AppClaims.OrganizationId), out var org) ? org : null,
            user.FindFirstValue(JwtRegisteredClaimNames.Aud) == AuthOptions.Audience(LoginSurface.CPanel) ? nameof(LoginSurface.CPanel) : nameof(LoginSurface.Customer));
    }

    private ClientInfo Client() => new(HttpContext.GetClientIp(), Request.Headers.UserAgent.ToString());

    private SignInResponse ToResponse(SignInOutcome outcome) =>
        outcome.Session is { } session
            ? new SignInResponse(SignInNextStep.Done, null, null, WriteSession(session))
            : new SignInResponse(outcome.Step!.Next, outcome.Step.StepToken, outcome.Step.ExpiresAt, null);

    private SessionResponse WriteSession(SignInSession session)
    {
        var expires = session.RefreshTokenExpiresAt;

        Response.Cookies.Append(RefreshCookie, session.RefreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = RefreshCookiePath,
            Expires = expires,
            IsEssential = true,
        });

        // Readable by the SPA so it can echo it in X-CSRF-Token (double submit). Not a secret by itself.
        Response.Cookies.Append(CsrfCookie, session.CsrfToken, new CookieOptions
        {
            HttpOnly = false,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Expires = expires,
            IsEssential = true,
        });

        return new SessionResponse(
            session.AccessToken.Token,
            session.AccessToken.ExpiresAt,
            session.User,
            session.RecoveryCodes);
    }

    private void ClearCookies()
    {
        Response.Cookies.Delete(RefreshCookie, new CookieOptions { Path = RefreshCookiePath, Secure = true, SameSite = SameSiteMode.Strict });
        Response.Cookies.Delete(CsrfCookie, new CookieOptions { Path = "/", Secure = true, SameSite = SameSiteMode.Strict });
    }

    /// <summary>CSRF protection for cookie-based endpoints (SEC-AUTH-14): allowed Origin + matching double-submit token.</summary>
    private bool IsCookieRequestTrusted()
    {
        var origin = Request.Headers.Origin.ToString();
        if (origin.Length > 0 && !cors.Value.AllowedOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        var header = Request.Headers[CsrfHeader].ToString();
        var cookie = Request.Cookies[CsrfCookie] ?? string.Empty;
        return header.Length is > 0 and <= 128
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(header), Encoding.UTF8.GetBytes(cookie));
    }
}

public sealed record PasswordSignInRequest(string? Email, string? Password, string? CaptchaToken);

/// <summary>
/// Result of a sign-in or activation step: <c>next</c> tells the client what to show. With <c>Done</c> the session is
/// included (only when MFA is not required – Development); otherwise <c>stepToken</c> carries on to the next step.
/// </summary>
public sealed record SignInResponse(SignInNextStep Next, string? StepToken, DateTimeOffset? ExpiresAt, SessionResponse? Session);

public sealed record MfaVerifyRequest(string? StepToken, string? Code, string? RecoveryCode);

public sealed record SetPasswordRequest(string? StepToken, string? NewPassword);

public sealed record StepRequest(string? StepToken);

public sealed record ForgotPasswordRequest(string? Email, string? CaptchaToken);

public sealed record ResetPasswordRequest(string? Token, string? NewPassword);

public sealed record MessageResponse(string Message);

public sealed record MfaConfirmRequest(string? StepToken, string? Code);

/// <param name="RecoveryCodes">Only after activation – shown once, never retrievable again.</param>
public sealed record SessionResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    SignedInUser User,
    IReadOnlyList<string>? RecoveryCodes);

public sealed record CurrentSessionResponse(Guid UserId, string Role, Guid? OrganizationId, string Surface);