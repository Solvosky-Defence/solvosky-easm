namespace SolvoSky.Easm.Application.Identity;

/// <summary>One reason a password was rejected. <c>Code</c> is stable for the frontend; <c>Message</c> is safe to show.</summary>
public sealed record PasswordRuleViolation(string Code, string Message);

/// <summary>
/// Password rules (NIST SP 800-63B, SEC-AUTH-02, FR-AUTH-10/16): 12–128 characters, any characters allowed,
/// no composition rules, not a common or breached password, not containing the email name or organisation name.
/// Checked on the server for every new or changed password – the frontend only mirrors the rules for convenience.
/// </summary>
public sealed class PasswordPolicy(ICommonPasswordList commonPasswords, IBreachedPasswordChecker breachedPasswords)
{
    public const int MinLength = 12;
    public const int MaxLength = 128;

    /// <summary>Parts shorter than this are not checked (e.g. "jo" in jo@example.com would block too much).</summary>
    private const int MinContextLength = 4;

    public async Task<IReadOnlyList<PasswordRuleViolation>> ValidateAsync(
        string? password,
        string? email,
        string? organizationName,
        CancellationToken cancellationToken)
    {
        var violations = new List<PasswordRuleViolation>();
        password ??= string.Empty;

        // Length is counted in Unicode code points (spaces and emoji allowed), not UTF-16 units.
        var length = password.EnumerateRunes().Count();
        if (length < MinLength)
        {
            violations.Add(new("password_too_short", $"Use at least {MinLength} characters."));
        }

        if (length > MaxLength)
        {
            violations.Add(new("password_too_long", $"Use at most {MaxLength} characters."));
        }

        if (password.Length > 0 && password.All(c => c == password[0]))
        {
            violations.Add(new("password_repeated_character", "Do not repeat one character."));
        }

        if (commonPasswords.Contains(password))
        {
            violations.Add(new("password_common", "This password is too common. Choose a less predictable one."));
        }

        var lower = password.ToLowerInvariant();
        foreach (var part in ContextParts(email, organizationName))
        {
            if (lower.Contains(part, StringComparison.Ordinal))
            {
                violations.Add(new("password_contains_personal_info", "Do not use your email name or organisation name in the password."));
                break;
            }
        }

        // Only call the breach service when the cheaper local rules pass (and never for over-long input).
        if (violations.Count == 0
            && await breachedPasswords.CheckAsync(password, cancellationToken) == BreachCheckResult.Breached)
        {
            violations.Add(new("password_breached", "This password has appeared in a data breach. Choose a different one."));
        }

        return violations;
    }

    private static IEnumerable<string> ContextParts(string? email, string? organizationName)
    {
        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(email))
        {
            var localPart = email.Split('@')[0];
            parts.AddRange(localPart.Split(['.', '_', '-', '+'], StringSplitOptions.RemoveEmptyEntries));
            parts.Add(localPart);
        }

        if (!string.IsNullOrWhiteSpace(organizationName))
        {
            parts.AddRange(organizationName.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        parts.Add("solvosky");

        return parts
            .Select(p => p.Trim().ToLowerInvariant())
            .Where(p => p.Length >= MinContextLength)
            .Distinct(StringComparer.Ordinal);
    }
}