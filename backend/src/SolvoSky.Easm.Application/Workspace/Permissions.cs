using SolvoSky.Easm.Domain.Identity;

namespace SolvoSky.Easm.Application.Workspace;

/// <summary>
/// Permission codes checked in code (SRS FR-ROLE-07). They match <c>catalog.permissions</c>; endpoints use them
/// through <c>[RequirePermission]</c>, never role names.
/// </summary>
public static class Permissions
{
    public const string AdminPanelAccess = "admin.panel.access";
    public const string PlatformActivityView = "platform.activity.view";
    public const string PlatformSettingsManage = "platform.settings.manage";
    public const string OrganizationsManage = "organizations.manage";
    public const string OrganizationsSwitch = "organizations.switch";
    public const string SubscriptionsManage = "subscriptions.manage";
    public const string UsersOrgAdminCreate = "users.org-admin.create";
    public const string UsersAnalystCreate = "users.analyst.create";
    public const string UsersManage = "users.manage";
    public const string WatchListView = "watchlist.view";
    public const string WatchListManage = "watchlist.manage";
    public const string IdentifiersVerify = "identifiers.verify";
    public const string ScansStart = "scans.start";
    public const string FindingsView = "findings.view";
    public const string FindingsStatusChange = "findings.status.change";
    public const string FindingsComment = "findings.comment";
    public const string FindingsAssign = "findings.assign";
    public const string FindingsSensitiveReveal = "findings.sensitive.reveal";
    public const string TakedownsCreate = "takedowns.create";
    public const string PoaUpload = "poa.upload";
    public const string ReportsGenerate = "reports.generate";
    public const string AuditView = "audit.view";
    public const string SettingsOrganizationManage = "settings.organization.manage";

    public static readonly IReadOnlyList<string> All =
    [
        AdminPanelAccess, PlatformActivityView, PlatformSettingsManage, OrganizationsManage, OrganizationsSwitch,
        SubscriptionsManage, UsersOrgAdminCreate, UsersAnalystCreate, UsersManage, WatchListView, WatchListManage,
        IdentifiersVerify, ScansStart, FindingsView, FindingsStatusChange, FindingsComment, FindingsAssign,
        FindingsSensitiveReveal, TakedownsCreate, PoaUpload, ReportsGenerate, AuditView, SettingsOrganizationManage,
    ];

    /// <summary>
    /// Default role matrix (SRS 2.2), seeded into <c>catalog.role_permissions</c> by migration. The database is
    /// the source of truth at run time; this list only feeds the seed and its tests.
    /// [ASSUMPTION] Revealing masked values (SEC-AZ-09) is granted to Org Admins, not Analysts.
    /// </summary>
    public static readonly IReadOnlyDictionary<UserRole, IReadOnlyList<string>> DefaultMatrix =
        new Dictionary<UserRole, IReadOnlyList<string>>
        {
            [UserRole.SuperAdmin] = All,
            [UserRole.OrgAdmin] =
            [
                UsersAnalystCreate, UsersManage, WatchListView, FindingsView, FindingsStatusChange, FindingsComment,
                FindingsAssign, FindingsSensitiveReveal, TakedownsCreate, PoaUpload, ReportsGenerate, AuditView,
                SettingsOrganizationManage,
            ],
            [UserRole.Analyst] =
            [
                WatchListView, FindingsView, FindingsStatusChange, FindingsComment, FindingsAssign, TakedownsCreate,
                ReportsGenerate, AuditView,
            ],
        };
}