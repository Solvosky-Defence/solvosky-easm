import { Power, PowerOff } from 'lucide-react'
import { useState } from 'react'
import { useScanningStatus, useSetScanningEnabled } from '../../features/admin/api'
import { apiMessage } from '../../features/admin/format'
import { ScansTable } from '../../features/admin/scans'
import { ActionError } from '../../features/admin/tables'
import { AdminHeading, ConfirmModal, RowButton, StatusBadge } from '../../features/admin/ui'

/**
 * CPanel → Scans: every scan across organizations with progress and steps, and the platform kill switch
 * (AssetScope plan, "CPanel (Super Admin)").
 */
export function ScansPage() {
  const status = useScanningStatus()
  const setEnabled = useSetScanningEnabled()
  const [confirm, setConfirm] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const enabled = status.data?.enabled ?? true

  const toggle = (next: boolean) =>
    setEnabled.mutate(next, { onError: (e) => setError(apiMessage(e)) })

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
            {enabled ? (
              <RowButton
                tone="danger"
                disabled={setEnabled.isPending}
                onClick={() => setConfirm(true)}
              >
                <PowerOff className="size-3.5" aria-hidden="true" />
                Stop all scanning
              </RowButton>
            ) : (
              <RowButton
                tone="primary"
                disabled={setEnabled.isPending}
                onClick={() => toggle(true)}
              >
                <Power className="size-3.5" aria-hidden="true" />
                Switch scanning on
              </RowButton>
            )}
          </>
        }
      />
      <ActionError message={error} onClose={() => setError(null)} />
      {!enabled && (
        <p className="mb-4 rounded-xl border border-critical/30 bg-critical/10 px-4 py-2.5 text-[12.5px] text-critical">
          Scanning is switched off platform-wide. New and queued scans are skipped until it is
          switched on again.
        </p>
      )}
      <ScansTable title="Scan runs" />
      {confirm && (
        <ConfirmModal
          title="Stop all scanning?"
          message="Every running scan stops at its next target (within about a minute) and queued scans are skipped. Automatic scans resume when you switch scanning on again."
          confirmLabel="Stop all scanning"
          onConfirm={() => toggle(false)}
          onClose={() => setConfirm(false)}
        />
      )}
    </>
  )
}
