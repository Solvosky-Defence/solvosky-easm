using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SolvoSky.Easm.Application.Common.Caching;

/// <summary>
/// A cache key in the mandatory format <c>easm:{env}:{scope}:{area}:{name}[:{params}]</c> (foundation 13).
/// Organisation-scoped keys always contain the organisation ID. Parameters are normalised (names sorted,
/// lower-case, URL-escaped) so equal queries share one key and different values can never collide.
/// </summary>
public sealed partial class CacheKey
{
    private const int MaxParameterLength = 128;

    private CacheKey(string scope, string area, string name, string? parameters)
    {
        Scope = scope;
        Area = area;
        Name = name;
        Parameters = parameters;
    }

    public string Scope { get; }

    public string Area { get; }

    public string Name { get; }

    public string? Parameters { get; }

    /// <summary>Key for data owned by one organisation (dashboard, counts, enabled modules …).</summary>
    public static CacheKey ForOrganization(Guid organizationId, string area, string name, params (string Name, object? Value)[] parameters)
    {
        if (organizationId == Guid.Empty)
        {
            throw new ArgumentException("An organisation ID is required for organisation-scoped cache keys.", nameof(organizationId));
        }

        return Create($"org:{organizationId:N}", area, name, parameters);
    }

    /// <summary>Key for Super Admin platform data (overview KPIs …).</summary>
    public static CacheKey ForPlatform(string area, string name, params (string Name, object? Value)[] parameters) =>
        Create("platform", area, name, parameters);

    /// <summary>Key for reference data (module registry, plans, identifier types …).</summary>
    public static CacheKey ForReference(string area, string name, params (string Name, object? Value)[] parameters) =>
        Create("ref", area, name, parameters);

    public string ToKey(string environmentPrefix)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentPrefix);

        var key = $"easm:{environmentPrefix}:{Scope}:{Area}:{Name}";
        return Parameters is null ? key : $"{key}:{Parameters}";
    }

    public override string ToString() => ToKey("env");

    private static CacheKey Create(string scope, string area, string name, (string Name, object? Value)[] parameters)
    {
        ValidateSegment(area, nameof(area));
        ValidateSegment(name, nameof(name));

        return new CacheKey(scope, area, name, NormalizeParameters(parameters));
    }

    private static void ValidateSegment(string value, string paramName)
    {
        if (string.IsNullOrEmpty(value) || !SegmentRegex().IsMatch(value))
        {
            throw new ArgumentException("Cache key segments must be lower-case letters, digits, '.' or '-' (max 64).", paramName);
        }
    }

    private static string? NormalizeParameters((string Name, object? Value)[]? parameters)
    {
        if (parameters is null || parameters.Length == 0)
        {
            return null;
        }

        var normalized = parameters
            .Select(p => (Name: (p.Name ?? string.Empty).Trim().ToLowerInvariant(), Value: Format(p.Value)))
            .ToList();

        if (normalized.Any(p => p.Name.Length == 0))
        {
            throw new ArgumentException("Cache key parameter names must not be empty.", nameof(parameters));
        }

        if (normalized.Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() != normalized.Count)
        {
            throw new ArgumentException("Cache key parameter names must be unique.", nameof(parameters));
        }

        var joined = string.Join(
            '&',
            normalized
                .OrderBy(p => p.Name, StringComparer.Ordinal)
                .Select(p => $"{Uri.EscapeDataString(p.Name)}={Uri.EscapeDataString(p.Value)}"));

        return joined.Length <= MaxParameterLength
            ? joined
            : "h-" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(joined)));
    }

    private static string Format(object? value) => value switch
    {
        null => string.Empty,
        DateTimeOffset d => d.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
        DateTime d => d.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
        bool b => b ? "true" : "false",
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture).ToLowerInvariant(),
        _ => (value.ToString() ?? string.Empty).Trim().ToLowerInvariant(),
    };

    [GeneratedRegex("^[a-z0-9][a-z0-9.-]{0,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex SegmentRegex();
}

/// <summary>Standard cache tags for group invalidation (foundation 13).</summary>
public static class CacheTags
{
    public static string Organization(Guid organizationId) => $"org:{RequireId(organizationId):N}";

    public static string OrganizationArea(Guid organizationId, string area) =>
        $"org:{RequireId(organizationId):N}:{RequireArea(area)}";

    public static string Platform(string area) => $"platform:{RequireArea(area)}";

    public static string Reference(string area) => $"ref:{RequireArea(area)}";

    private static Guid RequireId(Guid id) =>
        id != Guid.Empty ? id : throw new ArgumentException("An organisation ID is required.", nameof(id));

    private static string RequireArea(string area) =>
        !string.IsNullOrWhiteSpace(area) && area.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '-' or '.')
            ? area
            : throw new ArgumentException("Tag areas must be lower-case letters, digits, '.' or '-'.", nameof(area));
}
