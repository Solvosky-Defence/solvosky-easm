using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Catalog;

// Platform-wide catalogues (SRS 3.7, ADR 0002). Not tenant-owned. Referenced in code by stable codes.
// Seeded by migrations; editing from the Admin Panel (Platform settings) is added in Phase C.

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
}

/// <summary>A page of a module (SRS 5.2), e.g. SurfaceWatch → Open Ports.</summary>
public sealed class SubModuleDefinition : Entity
{
    private SubModuleDefinition()
    {
    }

    public Guid ModuleDefinitionId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public int DisplayOrder { get; private set; }

    public string RouteKey { get; private set; } = string.Empty;

    public CatalogStatus Status { get; private set; }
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
