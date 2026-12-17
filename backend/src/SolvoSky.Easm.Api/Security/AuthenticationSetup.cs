using System.Security.Claims;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using SolvoSky.Easm.Application;
using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Domain.Identity;

namespace SolvoSky.Easm.Api.Security;

/// <summary>Claim names in our access tokens (short, no PII beyond IDs).</summary>
internal static class AppClaims
{
    public const string UserId = JwtRegisteredClaimNames.Sub;
    public const string SessionId = JwtRegisteredClaimNames.Sid;
    public const string Role = "role";
    public const string OrganizationId = "org";
}

internal static class AuthPolicies
{
    /// <summary>Super Admin signed in through the CPanel login (separate audience, SEC-AUTH-12).</summary>
    public const string SuperAdmin = "SuperAdmin";
}

/// <summary>
/// JWT bearer authentication (SEC-AUTH-06): HS256 only, issuer/audience/lifetime/signature validated, 30 s clock
/// skew, and a per-request session check so revocation and idle timeout apply immediately. Every endpoint requires
/// an authenticated user unless it is explicitly marked anonymous (SEC-AZ-02).
/// </summary>
internal static class AuthenticationSetup
{
    public static IServiceCollection AddApiAuthentication(this IServiceCollection services)
    {
        services.AddOptions<AuthOptions>()
            .BindConfiguration(AuthOptions.SectionName)
            .Validate(o => o.IsValid(), "Auth settings are invalid: Auth:SigningKey must be a base64 value of at least 32 bytes (set it with dotnet user-secrets) and lifetimes must be within the allowed ranges.")
            .Validate<IHostEnvironment>(
                (o, env) => o.RequireMfa || env.IsDevelopment() || env.IsEnvironment("Testing"),
                "Auth:RequireMfa = false is allowed only in Development. Two-step verification is mandatory everywhere else (SEC-AUTH-04).")
            .ValidateOnStart();

        services.AddHostedService<MfaModeWarning>();

        services.AddOptions<TurnstileOptions>()
            .BindConfiguration(TurnstileOptions.SectionName)
            .Validate(o => !string.IsNullOrWhiteSpace(o.SecretKey), "Turnstile:SecretKey is required (Cloudflare test key in Development, see docs/setup.md).")
            .ValidateOnStart();

        services.AddSignIn();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddScoped<ICurrentOrganization, HttpCurrentOrganization>();
        services.AddScoped<IClientAddress, HttpClientAddress>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<AuthOptions>>((jwt, auth) =>
            {
                var settings = auth.Value;
                jwt.MapInboundClaims = false;
                jwt.RequireHttpsMetadata = true;
                jwt.SaveToken = false;
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = settings.Issuer,
                    ValidateAudience = true,
                    ValidAudiences = [AuthOptions.Audience(LoginSurface.Customer), AuthOptions.Audience(LoginSurface.CPanel)],
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(settings.SigningKeyBytes()!) { KeyId = "easm-hs256-1" },
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = AppClaims.UserId,
                    RoleClaimType = AppClaims.Role,
                };
                jwt.Events = new JwtBearerEvents { OnTokenValidated = ValidateSessionAsync };
            });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(AuthPolicies.SuperAdmin, policy => policy
                .RequireAuthenticatedUser()
                .RequireClaim(AppClaims.Role, nameof(UserRole.SuperAdmin))
                .RequireClaim(JwtRegisteredClaimNames.Aud, AuthOptions.Audience(LoginSurface.CPanel)));

        return services;
    }

    private static async Task ValidateSessionAsync(TokenValidatedContext context)
    {
        var principal = context.Principal;
        if (!Guid.TryParse(principal?.FindFirstValue(AppClaims.SessionId), out var sessionId)
            || !Guid.TryParse(principal?.FindFirstValue(AppClaims.UserId), out var userId))
        {
            context.Fail("Missing session.");
            return;
        }

        var validator = context.HttpContext.RequestServices.GetRequiredService<SessionValidator>();
        if (!await validator.IsValidAsync(sessionId, userId, context.HttpContext.RequestAborted))
        {
            context.Fail("Session is no longer active.");
        }
    }
}

/// <summary>Signs access tokens with HS256 (decision S2). The key comes from configuration (secret store).</summary>
internal sealed class JwtAccessTokenIssuer(IOptions<AuthOptions> options, TimeProvider time) : IAccessTokenIssuer
{
    private readonly JsonWebTokenHandler _handler = new();

    public AccessToken Issue(User user, UserSession session)
    {
        var settings = options.Value;
        var now = time.GetUtcNow();
        var expires = now.Add(settings.AccessTokenLifetime);
        if (expires > session.ExpiresAt)
        {
            expires = session.ExpiresAt;
        }

        var claims = new Dictionary<string, object>
        {
            [AppClaims.UserId] = user.Id.ToString(),
            [AppClaims.SessionId] = session.Id.ToString(),
            [AppClaims.Role] = user.Role.ToString(),
            [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
        };
        if (user.OrganizationId is { } organizationId)
        {
            claims[AppClaims.OrganizationId] = organizationId.ToString();
        }

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = AuthOptions.Audience(session.Surface),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            Claims = claims,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(settings.SigningKeyBytes()!) { KeyId = "easm-hs256-1" },
                SecurityAlgorithms.HmacSha256),
        });

        return new AccessToken(token, expires);
    }
}

/// <summary>The signed-in user from the validated access token (replaces the anonymous default).</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid? UserId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirstValue(AppClaims.UserId), out var id) ? id : null;

    public bool IsSuperAdmin =>
        accessor.HttpContext?.User.FindFirstValue(AppClaims.Role) == nameof(UserRole.SuperAdmin);
}

/// <summary>Address of the request's client after the trusted-proxy (forwarded headers) processing.</summary>
internal sealed class HttpClientAddress(IHttpContextAccessor accessor) : IClientAddress
{
    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}

/// <summary>
/// Organisation of the request: from the token for Org Admins and Analysts (never from a header – SEC-AZ-03).
/// Super Admin workspace switching (X-Organization-Id, audited) is added in task B8.
/// </summary>
internal sealed class HttpCurrentOrganization(IHttpContextAccessor accessor) : ICurrentOrganization
{
    public Guid? OrganizationId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirstValue(AppClaims.OrganizationId), out var id) ? id : null;
}
/// <summary>Logs a clear warning at start-up while the authenticator step is switched off (Development only).</summary>
internal sealed partial class MfaModeWarning(IOptions<AuthOptions> options, ILogger<MfaModeWarning> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!options.Value.RequireMfa)
        {
            LogMfaOff(logger);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Two-step verification (Auth:RequireMfa) is OFF – Development testing only. Turn it on before any shared or production use.")]
    private static partial void LogMfaOff(ILogger logger);
}