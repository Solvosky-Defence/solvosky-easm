using System.Security.Cryptography;
using System.Text;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Identity;

namespace SolvoSky.Easm.Infrastructure.Security;

/// <summary>
/// ASP.NET Core Identity's password hasher (PBKDF2-HMAC-SHA512, 128-bit salt, format v3) – a reviewed implementation
/// instead of our own crypto (ADR 0005). Iterations follow OWASP's recommendation for PBKDF2-HMAC-SHA512.
/// Hashes created with fewer iterations are re-hashed after the next successful sign-in.
/// </summary>
internal sealed class IdentityPasswordHasher : IPasswordHasher
{
    public const int Iterations = 210_000;

    private static readonly object HashSubject = new();

    private readonly PasswordHasher<object> _hasher = new(Options.Create(new PasswordHasherOptions
    {
        CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3,
        IterationCount = Iterations,
    }));

    public string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        return _hasher.HashPassword(HashSubject, password);
    }

    public PasswordVerification Verify(string hash, string password)
    {
        if (string.IsNullOrEmpty(hash) || string.IsNullOrEmpty(password))
        {
            return PasswordVerification.Failed;
        }

        try
        {
            return _hasher.VerifyHashedPassword(HashSubject, hash, password) switch
            {
                PasswordVerificationResult.Success => PasswordVerification.Success,
                PasswordVerificationResult.SuccessRehashNeeded => PasswordVerification.SuccessRehashNeeded,
                _ => PasswordVerification.Failed,
            };
        }
        catch (FormatException)
        {
            // Corrupt or foreign hash format: treat as a failed attempt, never as success.
            return PasswordVerification.Failed;
        }
    }
}

/// <summary>
/// Local list of very common passwords (embedded resource <c>Security/common-passwords.txt</c>, one per line,
/// compared case-insensitively). Always checked, also when the breach service is down.
/// The bundled list can be replaced with a larger one (e.g. SecLists "10k-most-common", MIT licence) without code changes.
/// </summary>
internal sealed class EmbeddedCommonPasswordList : ICommonPasswordList
{
    private const string ResourceSuffix = "Security.common-passwords.txt";

    private static readonly Lazy<HashSet<string>> Passwords = new(Load);

    public bool Contains(string password) =>
        !string.IsNullOrEmpty(password) && Passwords.Value.Contains(password.Trim().ToLowerInvariant());

    internal static int Count => Passwords.Value.Count;

    private static HashSet<string> Load()
    {
        var assembly = typeof(EmbeddedCommonPasswordList).Assembly;
        var name = assembly.GetManifestResourceNames().Single(n => n.EndsWith(ResourceSuffix, StringComparison.Ordinal));

        using var stream = assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Embedded resource {name} is missing.");
        using var reader = new StreamReader(stream, Encoding.UTF8);

        var set = new HashSet<string>(StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            var entry = line.Trim();
            if (entry.Length > 0 && !entry.StartsWith('#'))
            {
                set.Add(entry.ToLowerInvariant());
            }
        }

        return set;
    }
}

/// <summary>Settings section <c>PasswordPolicy</c>.</summary>
public sealed class PasswordPolicySettings
{
    public const string SectionName = "PasswordPolicy";

    /// <summary>Check new passwords against Have I Been Pwned (FR-AUTH-16). Off only in automated tests.</summary>
    public bool CheckBreachedPasswords { get; set; } = true;
}

/// <summary>
/// Have I Been Pwned "Pwned Passwords" k-anonymity range API (FR-AUTH-16, SEC-AUTH-02):
/// only the first 5 hex characters of the SHA-1 hash leave the server; the full hash and the password never do.
/// <c>Add-Padding</c> hides the real response size. Fails open (returns Unavailable) so an outage cannot block
/// every password change; the local rules still apply and the event is logged.
/// </summary>
internal sealed partial class PwnedPasswordsChecker(
    HttpClient http,
    IOptions<PasswordPolicySettings> options,
    ILogger<PwnedPasswordsChecker> logger) : IBreachedPasswordChecker
{
    public async Task<BreachCheckResult> CheckAsync(string password, CancellationToken cancellationToken)
    {
        if (!options.Value.CheckBreachedPasswords || string.IsNullOrEmpty(password))
        {
            return BreachCheckResult.NotFound;
        }

        var (prefix, suffix) = HashParts(password);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"range/{prefix}", UriKind.Relative));
            request.Headers.Add("Add-Padding", "true");

            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogUnavailable(logger, (int)response.StatusCode);
                return BreachCheckResult.Unavailable;
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return IsListed(body, suffix) ? BreachCheckResult.Breached : BreachCheckResult.NotFound;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            LogUnavailable(logger, 0);
            return BreachCheckResult.Unavailable;
        }
    }

    /// <summary>Upper-case SHA-1 hex split into the 5-character prefix sent to the API and the 35-character suffix.</summary>
    internal static (string Prefix, string Suffix) HashParts(string password)
    {
#pragma warning disable CA5350 // SHA-1 is required by the HIBP range protocol; it is not used to protect our data.
        var hex = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(password)));
#pragma warning restore CA5350
        return (hex[..5], hex[5..]);
    }

    /// <summary>Response lines are "SUFFIX:COUNT"; padding lines have count 0 and never match.</summary>
    internal static bool IsListed(string responseBody, string suffix)
    {
        foreach (var rawLine in responseBody.Split('\n'))
        {
            var line = rawLine.Trim();
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon != suffix.Length
                || !line.AsSpan(0, colon).Equals(suffix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return long.TryParse(line.AsSpan(colon + 1), out var count) && count > 0;
        }

        return false;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Breached-password service unavailable (status {StatusCode}); local password rules applied only")]
    private static partial void LogUnavailable(ILogger logger, int statusCode);
}