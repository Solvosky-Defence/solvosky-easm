import { useScanningStatus } from '../../features/admin/api'
import { KillSwitchButton } from '../../features/admin/KillSwitch'
import { ScansTable } from '../../features/admin/scans'
import { AdminHeading, StatusBadge } from '../../features/admin/ui'

/**
 * CPanel → Scans: every scan across organizations with progress and steps, and the platform kill switch
 * (AssetScope plan, "CPanel (Super Admin)"). Limits and speed are under Platform settings → Scanning.
 */
export function ScansPage() {
  const status = useScanningStatus()
  const enabled = status.data?.enabled ?? true

  return (
    <>
      <AdminHeading
        title="Scans"
        description="Scan runs of every organization: queued, running and finished, with their steps. Scans run in the Worker, never inside a web request."
        actions={
          <>
            {status.data && (
              <span className="text-xs text-muted-foreground">
                {status.data.running} running · {status.data.queued} queued · limit{' '}
                {status.data.dailyManualLimit} manual scans per module per day
              </span>
            )}
            <StatusBadge status={enabled ? 'Enabled' : 'Paused'} />
            <KillSwitchButton enabled={enabled} disabled={!status.data} />
          </>
        }
      />
      {!enabled && (
        <p className="mb-4 rounded-xl border border-critical/30 bg-critical/10 px-4 py-2.5 text-[12.5px] text-critical">
          Scanning is switched off platform-wide. New and queued scans are skipped until it is
          switched on again.
        </p>
      )}
      <ScansTable title="Scan runs" />
    </>
  )
}
