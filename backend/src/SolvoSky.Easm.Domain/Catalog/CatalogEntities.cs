using System.Globalization;

using SolvoSky.Easm.Domain.Common;
using SolvoSky.Easm.Domain.Identity;

namespace SolvoSky.Easm.Domain.Catalog;

// Platform-wide catalogues (SRS 3.7, ADR 0002). Not tenant-owned. Referenced in code by stable codes.
// Seeded by migrations; modules, sub-modules and platform settings are edited in CPanel → Platform settings.

/// <summary>Release status shown in the UI: Hidden items are never returned to the frontend.</summary>
public enum CatalogStatus
{
    Active,
    Beta,
    ComingSoon,
    Hidden,
}

/// <summary>A security module in the workspace sidebar (SRS FR-DYN-01), e.g. <c>surfacewatch</c>.</summary>
public sealed class ModuleDefinition : Entity
{
    public const int NameMaxLength = 100;

    private readonly List<SubModuleDefinition> _subModules = [];

    private ModuleDefinition()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public int DisplayOrder { get; private set; }

    /// <summary>Frontend icon mapping key (the frontend holds only key → icon).</summary>
    public string IconKey { get; private set; } = string.Empty;

    /// <summary>Frontend route key, e.g. <c>surfacewatch</c> → <c>/app/m/surfacewatch</c>.</summary>
    public string RouteKey { get; private set; } = string.Empty;

    public CatalogStatus Status { get; private set; }

    public IReadOnlyCollection<SubModuleDefinition> SubModules => _subModules;

    /// <summary>Changes what people see; the code, icon and route stay fixed because code refers to them.</summary>
    public void Update(string name, CatalogStatus status)
    {
        Name = CatalogName.Normalise(name);
        Status = status;
    }

    public void MoveTo(int displayOrder) => DisplayOrder = displayOrder;
}

/// <summary>A page of a module (SRS 5.2), e.g. SurfaceWatch → Open Ports.</summary>
public sealed class SubModuleDefinition : Entity
{
    private readonly List<ColumnDefinition> _columns = [];

    private SubModuleDefinition()
    {
    }

    public Guid ModuleDefinitionId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public int DisplayOrder { get; private set; }

    public string RouteKey { get; private set; } = string.Empty;

    public CatalogStatus Status { get; private set; }

    /// <summary>Result table columns of this page, in display order (SRS FR-DYN-15).</summary>
    public IReadOnlyCollection<ColumnDefinition> Columns => _columns;

    public void Update(string name, CatalogStatus status, int displayOrder)
    {
        Name = CatalogName.Normalise(name);
        Status = status;
        DisplayOrder = displayOrder;
    }
}

internal static class CatalogName
{
    public static string Normalise(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var value = name.Trim();
        return value.Length <= ModuleDefinition.NameMaxLength
            ? value
            : throw new ArgumentException("The name is too long.", nameof(name));
    }
}

/// <summary>
/// How a column's values are shown. Each kind has one fixed look in every module table
/// (frontend <c>features/modules/cells.tsx</c>), e.g. <see cref="Id"/> = cyan monospace alert ID.
/// </summary>
public enum ColumnKind
{
    Id,
    Mono,
    MonoStrong,
    Text,
    Muted,
    LongText,
    Domain,
    Severity,
    Status,
    Date,
    Score,
    Tags,
    Masked,
    Grade,
    Days,
    Blacklist,
    Ssl,
    Record,
    Actions,

    /// <summary>A date with the remaining days on a second line (e.g. domain expiry). Added last: stored as text.</summary>
    Expiry,

    /// <summary>Result of one check as a coloured pill (e.g. SPF "Hard fail"); the tone comes with the row data.</summary>
    Check,

    /// <summary>Overall verdict with a shield icon (e.g. Spoof-protected / Spoofable); the tone comes with the row data.</summary>
    Verdict,

    /// <summary>WHOIS privacy shown as an icon (Enabled / Disabled / Unknown) with a tooltip.</summary>
    Privacy,
}

/// <summary>
/// A column of a sub-module's results table (SRS FR-DYN-15). Labels, order and visibility are data,
/// so the Super Admin can change tables without a release (editing in Phase C).
/// </summary>
public sealed class ColumnDefinition : Entity
{
    private ColumnDefinition()
    {
    }

    public Guid SubModuleDefinitionId { get; private set; }

    /// <summary>Field name in the result row; also the API sort/filter key (Phase F).</summary>
    public string Key { get; private set; } = string.Empty;

    public string Header { get; private set; } = string.Empty;

    public ColumnKind Kind { get; private set; }

    public int DisplayOrder { get; private set; }

    /// <summary>Users may hide the column from the "Columns" menu.</summary>
    public bool IsOptional { get; private set; }

    /// <summary>The API accepts this key in <c>sort</c> (allow-list, Phase F).</summary>
    public bool IsSortable { get; private set; }

    /// <summary>Switched off columns are not returned to the frontend.</summary>
    public bool IsVisible { get; private set; }
}

/// <summary>Watch List identifier type (SRS FR-WL-01, FR-DYN-04), e.g. <c>domain</c>, <c>bin-number</c>.</summary>
public sealed class IdentifierTypeDefinition : Entity
{
    private IdentifierTypeDefinition()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    /// <summary>Key of the server-side validation rule used for values of this type.</summary>
    public string ValidationRule { get; private set; } = string.Empty;

    public int DisplayOrder { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>
    /// Changes the label, the order and whether new identifiers of this type can be added. The code and the
    /// validation rule stay fixed because scanners rely on them.
    /// </summary>
    public void Update(string name, bool isActive, int displayOrder)
    {
        Name = CatalogName.Normalise(name);
        IsActive = isActive;
        DisplayOrder = displayOrder;
    }
}

/// <summary>A named right such as <c>findings.status.change</c> (SRS FR-ROLE-07, FR-DYN-05).</summary>
public sealed class PermissionDefinition : Entity
{
    private PermissionDefinition()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string Category { get; private set; } = string.Empty;

    public string? Description { get; private set; }
}

/// <summary>
/// One permission granted to a role (SRS FR-ROLE-07): the role matrix is data, not code, so custom roles
/// (FR-ROLE-08) only add rows. Code checks permission codes, never role names.
/// </summary>
public sealed class RolePermission : Entity
{
    private RolePermission()
    {
    }

    public UserRole Role { get; private set; }

    public string PermissionCode { get; private set; } = string.Empty;
}

public enum SettingValueType
{
    String,
    Integer,
    Boolean,
}

/// <summary>Typed platform setting (SRS FR-DYN-11). Never holds secrets – those live in the secret store.</summary>
public sealed class PlatformSetting : Entity
{
    private PlatformSetting()
    {
    }

    public string Key { get; private set; } = string.Empty;

    public string Value { get; private set; } = string.Empty;

    public SettingValueType ValueType { get; private set; }

    public string? Description { get; private set; }

    /// <summary>
    /// A setting that is stored the first time a Super Admin changes it. Until then there is no row and the server's
    /// own configuration applies.
    /// </summary>
    public static PlatformSetting Create(string key, SettingValueType valueType, string value, string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var setting = new PlatformSetting { Key = key, ValueType = valueType, Description = description };
        setting.SetValue(value);
        return setting;
    }

    /// <summary>Changes the value. It must parse as the setting's type; the allowed range is checked by the use case.</summary>
    public void SetValue(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var valid = ValueType switch
        {
            SettingValueType.Integer => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
            SettingValueType.Boolean => value is "true" or "false",
            _ => value.Length is > 0 and <= 1000,
        };
        if (!valid)
        {
            throw new ArgumentException($"The value does not fit setting {Key}.", nameof(value));
        }

        Value = value;
    }

    /// <summary>Changes a Boolean setting (e.g. the scanning kill switch).</summary>
    public void SetBoolean(bool value)
    {
        if (ValueType != SettingValueType.Boolean)
        {
            throw new InvalidOperationException($"Setting {Key} is not a Boolean.");
        }

        Value = value ? "true" : "false";
    }
}

/// <summary>Global feature switch (SRS FR-DYN-12). Per-organisation overrides are added with organisations.</summary>
public sealed class FeatureFlag : Entity
{
    private FeatureFlag()
    {
    }

    public string Key { get; private set; } = string.Empty;

    public bool IsEnabled { get; private set; }

    public string? Description { get; private set; }
}