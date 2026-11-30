using System.Net.Mail;

namespace SolvoSky.Easm.Domain.Identity;

/// <summary>
/// A validated, normalised (trimmed, lower-case) email address. Emails are unique across the platform
/// and compared only in this normalised form.
/// </summary>
public sealed record EmailAddress
{
    public const int MaxLength = 254;

    private EmailAddress(string value) => Value = value;

    public string Value { get; }

    /// <summary>Part before the @ – used by the password policy to reject passwords containing it.</summary>
    public string LocalPart => Value[..Value.IndexOf('@', StringComparison.Ordinal)];

    public static bool TryCreate(string? input, out EmailAddress? email)
    {
        email = null;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var candidate = input.Trim().ToLowerInvariant();
        if (candidate.Length > MaxLength || candidate.Any(char.IsWhiteSpace) || candidate.Any(char.IsControl))
        {
            return false;
        }

        // MailAddress accepts display names ("Name <a@b>") – require that the parsed address is the whole input.
        if (!MailAddress.TryCreate(candidate, out var parsed) || parsed.Address != candidate)
        {
            return false;
        }

        var at = candidate.IndexOf('@', StringComparison.Ordinal);
        var domain = candidate[(at + 1)..];
        if (at < 1 || !domain.Contains('.', StringComparison.Ordinal) || domain.StartsWith('.') || domain.EndsWith('.'))
        {
            return false;
        }

        email = new EmailAddress(candidate);
        return true;
    }

    public static EmailAddress Create(string? input) =>
        TryCreate(input, out var email) ? email! : throw new ArgumentException("Invalid email address.", nameof(input));

    public override string ToString() => Value;
}