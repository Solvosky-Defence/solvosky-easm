using System.Text.RegularExpressions;

using FluentValidation;

using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Domain.Audit;

namespace SolvoSky.Easm.Application.Activity;

/// <summary>Validation of what the browser reports about the screen: workspace paths and visible texts.</summary>
internal static partial class ScreenRules
{
    /// <summary>Only workspace pages: /app followed by up to 6 plain segments (no query string, no dot segments).</summary>
    public static IRuleBuilderOptions<T, string> WorkspacePath<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty()
            .MaximumLength(UiEvent.PathMaxLength)
            .Matches(PathPattern())
            .Must(path => path is null || !path.Split('/').Any(segment => segment is "." or ".."))
            .WithMessage("Path must be a workspace page such as /app/findings.");

    /// <summary>Plain visible text: not empty, limited length, no control characters.</summary>
    public static IRuleBuilderOptions<T, string?> ScreenText<T>(this IRuleBuilder<T, string> rule, int maxLength) =>
        rule.NotEmpty().SafeText(maxLength);

    [GeneratedRegex("^/app(?:/[A-Za-z0-9._~-]{1,100}){0,6}/?$", RegexOptions.CultureInvariant)]
    private static partial Regex PathPattern();
}