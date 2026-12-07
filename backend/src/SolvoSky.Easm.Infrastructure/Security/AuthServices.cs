using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Authentication;

namespace SolvoSky.Easm.Infrastructure.Security;

/// <summary>
/// Step tokens between sign-in steps, protected with ASP.NET Core Data Protection (authenticated encryption,
/// purpose-bound). The expiry time is inside the encrypted payload, so the client can neither read nor extend it
/// (SEC-AUTH-04, threat T21).
/// </summary>
internal sealed class DataProtectionStepTokenProtector(IDataProtectionProvider provider, TimeProvider time) : IStepTokenProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("SolvoSky.Easm.Auth.StepToken.v1");

    public string Protect(StepToken token, TimeSpan lifetime)
    {
        ArgumentNullException.ThrowIfNull(token);
        var envelope = new Envelope(token, time.GetUtcNow().Add(lifetime));
        return _protector.Protect(JsonSerializer.Serialize(envelope));
    }

    public StepToken? Unprotect(string? token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 4096)
        {
            return null;
        }

        try
        {
            var envelope = JsonSerializer.Deserialize<Envelope>(_protector.Unprotect(token));
            return envelope is not null && time.GetUtcNow() < envelope.ExpiresAt ? envelope.Token : null;
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException)
        {
            return null; // tampered, expired or from another key ring
        }
    }

    private sealed record Envelope(StepToken Token, DateTimeOffset ExpiresAt);
}

/// <summary>Encrypts TOTP secrets at rest with Data Protection (SEC-DATA-03). Keys live outside the users table.</summary>
internal sealed class DataProtectionMfaSecretProtector(IDataProtectionProvider provider) : IMfaSecretProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("SolvoSky.Easm.Auth.MfaSecret.v1");

    public string Protect(byte[] secret) => Convert.ToBase64String(_protector.Protect(secret));

    public byte[] Unprotect(string protectedSecret) => _protector.Unprotect(Convert.FromBase64String(protectedSecret));

    /// <summary>
    /// Also reports whether the secret was encrypted with a key other than the current default key (Data Protection's
    /// "requires migration"), so the caller can encrypt it again with the current key. Revoked keys are still refused.
    /// </summary>
    public byte[] Unprotect(string protectedSecret, out bool encryptedWithOlderKey)
    {
        var data = Convert.FromBase64String(protectedSecret);
        if (_protector is IPersistedDataProtector persisted)
        {
            var secret = persisted.DangerousUnprotect(data, ignoreRevocationErrors: false, out var requiresMigration, out _);
            encryptedWithOlderKey = requiresMigration;
            return secret;
        }

        encryptedWithOlderKey = false;
        return _protector.Unprotect(data);
    }
}

/// <summary>
/// Cloudflare Turnstile server-side verification (SEC-AUTH-13): secret key never leaves the server, token is
/// single use, action and (in production) hostname are checked. Any error fails closed.
/// </summary>
internal sealed partial class TurnstileVerifier(
    HttpClient http,
    IOptions<TurnstileOptions> options,
    ILogger<TurnstileVerifier> logger) : ITurnstileVerifier
{
    public async Task<bool> VerifyAsync(string? token, string? remoteIp, string expectedAction, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(token) || token.Length > 2048)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(settings.SecretKey))
        {
            LogNotConfigured(logger);
            return false;
        }

        var form = new Dictionary<string, string>
        {
            ["secret"] = settings.SecretKey,
            ["response"] = token,
            ["idempotency_key"] = Guid.NewGuid().ToString(),
        };
        if (!string.IsNullOrWhiteSpace(remoteIp))
        {
            form["remoteip"] = remoteIp;
        }

        try
        {
            using var content = new FormUrlEncodedContent(form);
            using var response = await http.PostAsync(new Uri("turnstile/v0/siteverify", UriKind.Relative), content, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogUnavailable(logger, (int)response.StatusCode);
                return false;
            }

            var result = await response.Content.ReadFromJsonAsync<SiteVerifyResponse>(cancellationToken);
            if (result is null || !result.Success)
            {
                LogRejected(logger, string.Join(',', result?.ErrorCodes ?? []));
                return false;
            }

            // Test keys return no action / a fixed hostname, so both checks apply only when configured or present.
            if (!string.IsNullOrEmpty(result.Action) && !string.Equals(result.Action, expectedAction, StringComparison.Ordinal))
            {
                LogRejected(logger, "action-mismatch");
                return false;
            }

            if (settings.AllowedHostnames.Length > 0
                && !settings.AllowedHostnames.Contains(result.Hostname ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            {
                LogRejected(logger, "hostname-mismatch");
                return false;
            }

            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            LogUnavailable(logger, 0);
            return false;
        }
    }

    private sealed record SiteVerifyResponse(
        [property: JsonPropertyName("success")] bool Success,
        [property: JsonPropertyName("hostname")] string? Hostname,
        [property: JsonPropertyName("action")] string? Action,
        [property: JsonPropertyName("error-codes")] string[]? ErrorCodes);

    [LoggerMessage(Level = LogLevel.Error, Message = "Turnstile secret key is not configured; sign-in is blocked")]
    private static partial void LogNotConfigured(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Turnstile verification unavailable (status {StatusCode}); sign-in blocked")]
    private static partial void LogUnavailable(ILogger logger, int statusCode);

    [LoggerMessage(Level = LogLevel.Information, Message = "Turnstile token rejected: {Reason}")]
    private static partial void LogRejected(ILogger logger, string reason);
}