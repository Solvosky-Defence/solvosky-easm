using FluentValidation;

using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Application.Catalog;
using SolvoSky.Easm.Application.Dashboard;
using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Application.Settings;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Application;

public static class DependencyInjection
{
    /// <summary>Registers Application-layer services: validators and use-case handlers.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: false);

        // Use-case handlers (one class per use case – docs/foundation/01).
        services.AddScoped<GetModuleRegistryHandler>();
        services.AddScoped<PasswordPolicy>();
        services.AddScoped<CreateSuperAdminHandler>();

        return services;
    }

    /// <summary>
    /// Sign-in use cases. Registered only by the API, which also provides the token issuer (the Worker never signs
    /// anybody in).
    /// </summary>
    public static IServiceCollection AddSignIn(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<SignInService>();
        services.AddScoped<PasswordSignInHandler>();
        services.AddScoped<MfaSignInHandler>();
        services.AddScoped<SetInitialPasswordHandler>();
        services.AddScoped<BeginMfaEnrolmentHandler>();
        services.AddScoped<ConfirmMfaEnrolmentHandler>();
        services.AddScoped<RefreshSessionHandler>();
        services.AddScoped<SignOutHandler>();
        services.AddScoped<ForgotPasswordHandler>();
        services.AddScoped<ResetPasswordHandler>();
        services.AddScoped<RequestLostAuthenticatorCodeHandler>();
        services.AddScoped<VerifyLostAuthenticatorCodeHandler>();
        services.AddScoped<SessionValidator>();
        services.AddScoped<Reauthentication>();

        return services;
    }

    /// <summary>Super Admin Panel (CPanel) use cases. Registered only by the API; every endpoint requires the Super Admin policy.</summary>
    public static IServiceCollection AddAdminPanel(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<AdminContext>();
        services.AddScoped<UserInvitations>();

        services.AddScoped<CreateOrganizationHandler>();
        services.AddScoped<UpdateOrganizationHandler>();
        services.AddScoped<SetOrganizationSuspendedHandler>();
        services.AddScoped<DeleteOrganizationHandler>();
        services.AddScoped<ChangeSubscriptionHandler>();
        services.AddScoped<RenewSubscriptionHandler>();
        services.AddScoped<SetSubscriptionPausedHandler>();
        services.AddScoped<SetScanningHandler>();
        services.AddScoped<SetModuleScanModeHandler>();
        services.AddScoped<StartScanHandler>();
        services.AddScoped<CancelScanHandler>();
        services.AddScoped<GetScanningStatusHandler>();
        services.AddScoped<SetScanningEnabledHandler>();

        // Platform settings (General, Modules, Scanning, Plans, Identifier types).
        services.AddScoped<SettingsEditor>();
        services.AddScoped<GetGeneralSettingsHandler>();
        services.AddScoped<UpdateGeneralSettingsHandler>();
        services.AddScoped<GetScanningSettingsHandler>();
        services.AddScoped<UpdateScanningSettingsHandler>();
        services.AddScoped<GetModuleSettingsHandler>();
        services.AddScoped<UpdateModuleHandler>();
        services.AddScoped<ReorderModulesHandler>();
        services.AddScoped<GetPlanSettingsHandler>();
        services.AddScoped<UpdatePlanHandler>();
        services.AddScoped<GetIdentifierTypeSettingsHandler>();
        services.AddScoped<UpdateIdentifierTypesHandler>();
        services.AddScoped<GetIntegrationsHandler>();
        services.AddScoped<TestProviderHandler>();
        services.AddScoped<SendTestEmailHandler>();

        // Super Admin accounts and sessions.
        services.AddScoped<ListSuperAdminsHandler>();
        services.AddScoped<AddSuperAdminHandler>();
        services.AddScoped<ReissueSuperAdminPasswordHandler>();
        services.AddScoped<SetSuperAdminDisabledHandler>();
        services.AddScoped<EndSuperAdminSessionHandler>();

        services.AddScoped<CreateUserHandler>();
        services.AddScoped<UpdateUserHandler>();
        services.AddScoped<SetUserSuspendedHandler>();
        services.AddScoped<ResendInvitationHandler>();

        services.AddScoped<IdentifierOnboarding>();
        services.AddScoped<AddIdentifiersHandler>();
        services.AddScoped<ReviewIdentifierHandler>();
        services.AddScoped<RemoveIdentifierHandler>();

        services.AddScoped<FileTakedownHandler>();
        services.AddScoped<UpdateTakedownHandler>();

        return services;
    }

    /// <summary>
    /// Organisation workspace use cases (SRS 5): /me, module access and the Watch List. Registered only by the API,
    /// because they need the signed-in user and the organisation from the token.
    /// </summary>
    public static IServiceCollection AddWorkspace(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<WorkspaceContext>();
        services.AddScoped<ModuleAccess>();
        services.AddScoped<GetMeHandler>();
        services.AddScoped<GetWorkspaceModulesHandler>();
        services.AddScoped<GetWorkspaceModuleHandler>();
        services.AddScoped<ListWatchListHandler>();
        services.AddScoped<GetWatchListItemHandler>();

        // Team management for Org Admins (reuses the CPanel user use cases registered by AddAdminPanel).
        services.AddScoped<TeamGuard>();
        services.AddScoped<ListTeamHandler>();
        services.AddScoped<InviteAnalystHandler>();
        services.AddScoped<RenameTeamMemberHandler>();
        services.AddScoped<ResendTeamInvitationHandler>();
        services.AddScoped<SetTeamMemberSuspendedHandler>();

        // Findings (module tables, summary, detail, triage, comments, export).
        services.AddScoped<FindingAccess>();
        services.AddScoped<ListFindingsHandler>();
        services.AddScoped<GetFindingSummaryHandler>();
        services.AddScoped<GetFindingHandler>();
        services.AddScoped<ListFindingEventsHandler>();
        services.AddScoped<GetFindingHistoryHandler>();
        services.AddScoped<GetThreatMapHandler>();
        services.AddScoped<ChangeFindingStatusHandler>();
        services.AddScoped<AddFindingCommentHandler>();
        services.AddScoped<ListRecentScansHandler>();
        services.AddScoped<ExportFindingsHandler>();

        return services;
    }
}