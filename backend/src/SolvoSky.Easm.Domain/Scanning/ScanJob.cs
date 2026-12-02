using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Scanning;

/// <summary>Why a scan was started (SRS FR-SCN-01/16).</summary>
public enum ScanTrigger
{
    /// <summary>First scan of an identifier, started automatically when it is verified during onboarding.</summary>
    Onboarding,

    /// <summary>"Scan now" by a Super Admin.</summary>
    Manual,

    /// <summary>Recurring scan of a module set to Auto.</summary>
    Auto,
}

public enum ScanStatus
{
    Queued,
    Running,
    Succeeded,

    /// <summary>Finished, but some targets or sources failed; results that were verified are saved.</summary>
    Partial,
    Failed,
    Cancelled,

    /// <summary>Refused by a pre-check (scanning paused, subscription expired, nothing verified …); the reason is the error code.</summary>
    Skipped,
}

/// <summary>
/// One scan run of one module (optionally one sub-module and one identifier) for one organisation. The API only
/// queues it after the pre-checks; the Worker claims it (FOR UPDATE SKIP LOCKED), runs it and records the outcome.
/// A claim is a lease: a Worker that dies leaves the row with an expired lease and another Worker takes it over.
/// </summary>
public sealed class ScanJob : Entity, ITenantOwned
{
    public const int CodeMaxLength = 50;
    public const int ErrorMaxLength = 100;
    public const int MaxAttempts = 3;

    private ScanJob()
    {
    }

    private ScanJob(Guid organizationId, string moduleCode, string? subModuleCode, ScanTrigger trigger, Guid? requestedBy, Guid? identifierId, DateTimeOffset now)
    {
        OrganizationId = organizationId;
        ModuleCode = moduleCode;
        SubModuleCode = subModuleCode;
        Trigger = trigger;
        RequestedBy = requestedBy;
        IdentifierId = identifierId;
        Status = ScanStatus.Queued;
        NextAttemptAt = now;
    }

    public Guid OrganizationId { get; private set; }

    public string ModuleCode { get; private set; } = string.Empty;

    /// <summary>Null = every scannable sub-module of the module.</summary>
    public string? SubModuleCode { get; private set; }

    public ScanTrigger Trigger { get; private set; }

    /// <summary>User who asked for the scan; null for onboarding and automatic scans.</summary>
    public Guid? RequestedBy { get; private set; }

    /// <summary>Limits the scan to one verified identifier (onboarding scans); null = all verified identifiers.</summary>
    public Guid? IdentifierId { get; private set; }

    public ScanStatus Status { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset NextAttemptAt { get; private set; }

    public DateTimeOffset? LockedUntil { get; private set; }

    public DateTimeOffset? StartedAt { get; private set; }

    public DateTimeOffset? FinishedAt { get; private set; }

    public string? ErrorCode { get; private set; }

    public bool CancelRequested { get; private set; }

    public int TargetsTotal { get; private set; }

    public int TargetsDone { get; private set; }

    public int AssetsFound { get; private set; }

    public int FindingsOpened { get; private set; }

    public int FindingsResolved { get; private set; }

    public bool IsFinished => Status is ScanStatus.Succeeded or ScanStatus.Partial or ScanStatus.Failed or ScanStatus.Cancelled or ScanStatus.Skipped;

    public static ScanJob Queue(Guid organizationId, string moduleCode, string? subModuleCode, ScanTrigger trigger, Guid? requestedBy, Guid? identifierId, DateTimeOffset now)
    {
        if (organizationId == Guid.Empty)
        {
            throw new ArgumentException("An organisation is required.", nameof(organizationId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(moduleCode);
        if (moduleCode.Length > CodeMaxLength || subModuleCode?.Length > CodeMaxLength)
        {
            throw new ArgumentException("Module code is too long.");
        }

        return new ScanJob(organizationId, moduleCode, subModuleCode, trigger, requestedBy, identifierId, now);
    }

    /// <summary>A scan refused by a pre-check: kept so the CPanel shows why nothing ran.</summary>
    public static ScanJob Skipped(Guid organizationId, string moduleCode, string? subModuleCode, ScanTrigger trigger, Guid? requestedBy, Guid? identifierId, string reason, DateTimeOffset now)
    {
        var job = Queue(organizationId, moduleCode, subModuleCode, trigger, requestedBy, identifierId, now);
        job.Status = ScanStatus.Skipped;
        job.ErrorCode = Clip(reason);
        job.FinishedAt = now;
        return job;
    }

    public void SetTargets(int total)
    {
        TargetsTotal = Math.Max(0, total);
        TargetsDone = 0;
    }

    public void TargetDone() => TargetsDone = Math.Min(TargetsTotal, TargetsDone + 1);

    public void Count(int assetsFound, int findingsOpened, int findingsResolved)
    {
        AssetsFound += Math.Max(0, assetsFound);
        FindingsOpened += Math.Max(0, findingsOpened);
        FindingsResolved += Math.Max(0, findingsResolved);
    }

    public void Complete(bool partial, string? errorCode, DateTimeOffset now)
    {
        Status = partial ? ScanStatus.Partial : ScanStatus.Succeeded;
        ErrorCode = partial ? Clip(errorCode) : null;
        FinishedAt = now;
        LockedUntil = null;
    }

    /// <summary>Unexpected failure: retried with back-off (5, 10 min) until <see cref="MaxAttempts"/>, then Failed.</summary>
    public void Fail(string errorCode, DateTimeOffset now)
    {
        ErrorCode = Clip(errorCode);
        LockedUntil = null;
        if (Attempts < MaxAttempts && !CancelRequested)
        {
            Status = ScanStatus.Queued;
            NextAttemptAt = now.AddMinutes(5 * Math.Max(1, Attempts));
            return;
        }

        Status = ScanStatus.Failed;
        FinishedAt = now;
    }

    /// <summary>Skip at run time (a pre-check failed after queueing, e.g. scanning was paused meanwhile).</summary>
    public void SkipAtRun(string reason, DateTimeOffset now)
    {
        Status = ScanStatus.Skipped;
        ErrorCode = Clip(reason);
        FinishedAt = now;
        LockedUntil = null;
    }

    /// <summary>A queued scan is cancelled at once; a running one stops at the next target.</summary>
    public bool RequestCancel(DateTimeOffset now)
    {
        if (Status == ScanStatus.Queued)
        {
            Status = ScanStatus.Cancelled;
            FinishedAt = now;
            return true;
        }

        if (Status == ScanStatus.Running)
        {
            CancelRequested = true;
            return true;
        }

        return false;
    }

    public void MarkCancelled(DateTimeOffset now)
    {
        Status = ScanStatus.Cancelled;
        FinishedAt = now;
        LockedUntil = null;
    }

    private static string? Clip(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Length > ErrorMaxLength ? value[..ErrorMaxLength] : value;
}

public enum ScanStepStatus
{
    Succeeded,
    Failed,
    Skipped,
}

/// <summary>One step of a scan for one target (discover, resolve, probe, whois): progress and troubleshooting.</summary>
public sealed class ScanStep : Entity, ITenantOwned
{
    public const int StepMaxLength = 30;
    public const int TargetMaxLength = 253;

    private ScanStep()
    {
    }

    public Guid OrganizationId { get; private set; }

    public Guid ScanJobId { get; private set; }

    public string Step { get; private set; } = string.Empty;

    public string Target { get; private set; } = string.Empty;

    public ScanStepStatus Status { get; private set; }

    public int Items { get; private set; }

    public int DurationMs { get; private set; }

    public string? ErrorCode { get; private set; }

    public static ScanStep Record(ScanJob job, string step, string target, ScanStepStatus status, int items, TimeSpan duration, string? errorCode)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentException.ThrowIfNullOrWhiteSpace(step);
        ArgumentException.ThrowIfNullOrWhiteSpace(target);

        return new ScanStep
        {
            OrganizationId = job.OrganizationId,
            ScanJobId = job.Id,
            Step = step.Length > StepMaxLength ? step[..StepMaxLength] : step,
            Target = target.Length > TargetMaxLength ? target[..TargetMaxLength] : target,
            Status = status,
            Items = Math.Max(0, items),
            DurationMs = (int)Math.Clamp(duration.TotalMilliseconds, 0, int.MaxValue),
            ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Length > ScanJob.ErrorMaxLength ? errorCode[..ScanJob.ErrorMaxLength] : errorCode,
        };
    }
}
