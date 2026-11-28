using FluentValidation;

namespace SolvoSky.Easm.Application.Common.Validation;

/// <summary>
/// Shared FluentValidation rules (docs/foundation/07-validation.md). A null value passes these rules –
/// combine with <c>NotEmpty()</c> when the field is required. Messages never echo the input back.
/// </summary>
public static class ValidationRuleExtensions
{
    /// <summary>Single-line text: length limit and no control characters.</summary>
    public static IRuleBuilderOptions<T, string?> SafeText<T>(this IRuleBuilder<T, string?> ruleBuilder, int maxLength) =>
        ruleBuilder
            .Must(value => value is null || (value.Length <= maxLength && !value.Any(char.IsControl)))
            .WithMessage($"Must be at most {maxLength} characters and must not contain control characters.");

    /// <summary>Domain such as <c>example.com</c> – no scheme, path or port (see <see cref="DomainName"/>).</summary>
    public static IRuleBuilderOptions<T, string?> ValidDomain<T>(this IRuleBuilder<T, string?> ruleBuilder) =>
        ruleBuilder
            .Must(value => value is null || DomainName.TryNormalize(value, out _))
            .WithMessage("Enter a valid domain such as example.com, without https:// or a path.");

    /// <summary>Strictly formatted, globally routable IPv4/IPv6 address.</summary>
    public static IRuleBuilderOptions<T, string?> PublicIpAddress<T>(this IRuleBuilder<T, string?> ruleBuilder) =>
        ruleBuilder
            .Must(value => value is null || (IpAddressParser.TryParseStrict(value, out var ip) && IpRanges.IsPublic(ip)))
            .WithMessage("Enter a valid public IPv4 or IPv6 address. Private and reserved ranges are not allowed.");
}
