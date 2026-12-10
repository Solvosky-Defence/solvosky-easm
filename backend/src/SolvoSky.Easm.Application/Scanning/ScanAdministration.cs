using FluentValidation;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Domain.Scanning;

namespace SolvoSky.Easm.Application.Scanning;

// CPanel scan control (AssetScope plan, "CPanel (Super Admin)"): Scan now, scan list, progress, cancel and the
// platform kill switch. Nothing is scanned inside a request: the API checks and queues, the Worker runs.

/// <param name="SubModuleCode">Null = every scannable sub-module of the module.</param>
public sealed record StartScanRequest(string ModuleCode, string? SubModuleCode);

/// <param name="AlreadyQueued">A scan of this module was already waiting; the request joined it.</param>
public sealed record StartScanResult(Guid ScanId, ScanStatus Status, bool AlreadyQueued, DateTimeOffset RequestedAt);

public sealed class StartScanRequestValidator : AbstractValidator<StartScanRequest>
{
    public StartScanRequestValidator()
    {
        RuleFor(x => x.ModuleCode).NotEmpty().Matches("^[a-z0-9-]{1,50}$").WithMessage("Unknown module.");
        RuleFor(x => x.SubModuleCode).Matches("^[a-z0-9-]{1,50}$").When(x => x.SubModuleCode is not null).WithMessage("Unknown sub-module.");
    }
}

public sealed record ScanListItemDto(
    Guid Id,
    Guid OrganizationId,
    string? OrganizationName,
    string ModuleCode,
    string? SubModuleCode,
    ScanTrigger Trigger,
    ScanStatus Status,
    int ProgressPercent,
    int TargetsDone,
    int TargetsTotal,
    int AssetsFound,
    int FindingsOpened,
    int FindingsResolved,
    string? ErrorCode,
    bool CancelRequested,
    string? RequestedByName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt);

public sealed record ScanStepDto(string Step, string Target, ScanStepStatus Status, int Items, int DurationMs, string? ErrorCode, DateTimeOffset At);

public sealed record ScanDetailDto(ScanListItemDto Scan, IReadOnlyList<ScanStepDto> Steps);

/// <param name="OldestWaitingSince">
/// When the longest-waiting due scan was queued. A scan waits only seconds while a Worker runs; minutes of waiting
/// mean no Worker is processing scans (shown as a warning in the CPanel).
/// </param>
public sealed record ScanningStatusDto(bool Enabled, int DailyManualLimit, int Queued, int Running, DateTimeOffset? OldestWaitingSince);

/// <param name="Password">The Super Admin's own password, asked again for this action (SRS FR-AUTH-12).</param>
/// <param name="Code">Current authenticator code (required when the account uses two-step verification).</param>
public sealed record SetScanningEnabledRequest(bool Enabled, string? Password = null, string? Code = null);

public sealed class SetScanningEnabledRequestValidator : AbstractValidator<SetScanningEnabledRequest>
{
    public SetScanningEnabledRequestValidator()
    {
        RuleFor(x => x.Password).NotEmpty().WithMessage("Enter your password.");
        RuleFor(x => x.Password).Must(p => p is null || p.Length <= 1024).WithMessage("The password is too long.");
        RuleFor(x => x.Code).SafeText(20);
    }
}

public sealed class ScanListQuery : PagedQuery
{
    public static readonly string[] SortFields = ["createdAt", "finishedAt", "status", "module"];

    public Guid? OrganizationId { get; init; }

    public string? Module { get; init; }

    public ScanStatus? Status { get; init; }

    public ScanTrigger? Trigger { get; init; }

    public DateTimeOffset? From { get; init; }

    public DateTimeOffset? To { get; init; }
}

public sealed class ScanListQueryValidator : PagedQueryValidator<ScanListQuery>
{
    public ScanListQueryValidator()
    {
        RuleFor(x => x.Module).Matches("^[a-z0-9-]{1,50}$").When(x => x.Module is not null).WithMessage("Unknown module.");
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Trigger).IsInEnum();
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).When(x => x.From is not null && x.To is not null);
    }
}

/// <summary>Scan list, detail and the kill switch store (platform level: reads across organisations).</summary>
public interface IScanAdministration
{
    Task<PagedResult<ScanListItemDto>> ListAsync(ScanListQuery query, CancellationToken cancellationToken);

    Task<ScanDetailDto?> GetAsync(Guid scanId, CancellationToken cancellationToken);

    Task<(int Queued, int Running, DateTimeOffset? OldestWaitingSince)> CountActiveAsync(CancellationToken cancellationToken);

    /// <summary>Writes the kill switch and, when switching off, asks every running scan to stop. Saves at once.</summary>
    Task SetScanningEnabledAsync(bool enabled, CancellationToken cancellationToken);
}

/// <summary>Messages for scans refused by a pre-check (shown in the CPanel; never internal details).</summary>
public static class ScanSkipMessages
{
    public static string For(string? reason) => reason switch
    {
        ScanSkipReasons.KillSwitch => "Scanning is switched off platform-wide.",
        ScanSkipReasons.OrganizationCannotScan => "Scans need an active organization with scanning enabled and a Trial or Active subscription within its dates.",
        ScanSkipReasons.ModuleNotInPlan => "This module is not part of the organization's subscription.",
        ScanSkipReasons.ModuleNotScannable => "This module has no scanner yet.",
        ScanSkipReasons.NoVerifiedIdentifiers => "The organization has no verified identifier this module can scan. Add a domain, subdomain or IP address first.",
        ScanSkipReasons.DailyLimit => "The daily limit of manual scans for this module is reached. Try again tomorrow.",
        _ => "The scan could not be started.",
    };

    /// <summary>Problem code: "scanning_blocked" stays the code for an organisation that cannot scan (CPanel UI).</summary>
    public static string Code(string? reason) => reason == ScanSkipReasons.OrganizationCannotScan ? "scanning_blocked" : reason ?? "scan_not_started";
}

/// <summary>
/// "Scan now" (SRS FR-SCN-01): records the request on the module's scan setting, then queues a Manual scan through
/// the shared pre-checks. A refused scan is stored as Skipped (visible in the scan list) and answered with 422.
/// </summary>
public sealed class StartScanHandler(IAdminStore store, AdminContext context, IScanQueue queue)
{
    public async Task<StartScanResult> HandleAsync(Guid organizationId, StartScanRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (_, setting) = await ModuleScan.LoadAsync(store, organizationId, request.ModuleCode, cancellationToken);
        var subModule = request.SubModuleCode?.Trim().ToLowerInvariant();
        if (subModule is not null && !ScanModules.SubModulesOf(setting.ModuleCode).Contains(subModule))
        {
            throw new NotFoundException("sub-module");
        }

        setting.RecordRequest(context.ActorId, context.Now);
        await store.SaveChangesAsync(cancellationToken);

        // The queue saves on its own and writes the audit entry (scan.queued / scan.skipped).
        var result = await queue.EnqueueAsync(
            new ScanRequest(organizationId, setting.ModuleCode, subModule, ScanTrigger.Manual, context.ActorId, null),
            cancellationToken);
        if (result.Status == ScanStatus.Skipped)
        {
            throw new BusinessRuleException(ScanSkipMessages.Code(result.Reason), "Scan not started", ScanSkipMessages.For(result.Reason));
        }

        return new StartScanResult(result.ScanId, result.Status, result.AlreadyQueued, context.Now);
    }
}

/// <summary>Cancels a queued scan at once or asks a running one to stop at the next target.</summary>
public sealed class CancelScanHandler(IScanAdministration scans, IScanQueue queue, IAdminStore store, AdminContext context)
{
    public async Task HandleAsync(Guid scanId, CancellationToken cancellationToken)
    {
        var scan = await scans.GetAsync(scanId, cancellationToken) ?? throw new NotFoundException("scan");
        if (!await queue.CancelAsync(scan.Scan.OrganizationId, scanId, cancellationToken))
        {
            throw new ConflictException("scan_finished", "The scan has already finished.");
        }

        context.Audit(
            scan.Scan.OrganizationId,
            "scan.cancel-requested",
            $"Scan cancelled: {scan.Scan.ModuleCode}{(scan.Scan.SubModuleCode is null ? string.Empty : " / " + scan.Scan.SubModuleCode)} · {scan.Scan.OrganizationName}",
            "scan",
            scanId);
        await store.SaveChangesAsync(cancellationToken);
    }
}

public sealed class GetScanningStatusHandler(IScanAdministration scans, IPlatformSettings settings)
{
    public async Task<ScanningStatusDto> HandleAsync(CancellationToken cancellationToken)
    {
        var enabled = await settings.GetBoolAsync(ScanSettingKeys.Enabled, true, cancellationToken);
        var limit = Math.Clamp(await settings.GetIntAsync(ScanSettingKeys.DailyManualLimit, 10, cancellationToken), 1, 100);
        var (queued, running, oldestWaitingSince) = await scans.CountActiveAsync(cancellationToken);
        return new ScanningStatusDto(enabled, limit, queued, running, oldestWaitingSince);
    }
}

/// <summary>
/// Platform kill switch (SRS FR-SCN, plan "Abuse of Scan now"): off stops every scan at once. Needs the Super Admin's
/// password and authenticator code again (FR-AUTH-12).
/// </summary>
public sealed class SetScanningEnabledHandler(
    IScanAdministration scans,
    IAdminStore store,
    AdminContext context,
    GetScanningStatusHandler status,
    Reauthentication reauthentication)
{
    public async Task<ScanningStatusDto> HandleAsync(SetScanningEnabledRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await reauthentication.ConfirmAsync(request.Password, request.Code, cancellationToken);
        await scans.SetScanningEnabledAsync(request.Enabled, cancellationToken);
        context.Audit(
            null,
            request.Enabled ? "scanning.platform-enabled" : "scanning.platform-disabled",
            request.Enabled ? "Scanning switched on platform-wide" : "Scanning switched off platform-wide (kill switch); running scans asked to stop");
        await store.SaveChangesAsync(cancellationToken);
        return await status.HandleAsync(cancellationToken);
    }
}