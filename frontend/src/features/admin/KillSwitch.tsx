import { Power, PowerOff } from 'lucide-react'
import { useState } from 'react'
import { useSetScanningEnabled } from './api'
import { IdentityDialog } from './IdentityDialog'
import { RowButton } from './ui'

/** Stops or restarts all scanning. Both directions ask who you are again (SRS FR-AUTH-12). */
export function KillSwitchButton({ enabled, disabled }: { enabled: boolean; disabled?: boolean }) {
  const setEnabled = useSetScanningEnabled()
  // Which way the open dialog goes; kept while it is open, so a background refresh cannot turn the question around.
  const [asking, setAsking] = useState<'stop' | 'start' | null>(null)

  return (
    <>
      <RowButton
        tone={enabled ? 'danger' : 'primary'}
        disabled={disabled}
        onClick={() => setAsking(enabled ? 'stop' : 'start')}
      >
        {enabled ? (
          <PowerOff className="size-3.5" aria-hidden="true" />
        ) : (
          <Power className="size-3.5" aria-hidden="true" />
        )}
        {enabled ? 'Stop all scanning' : 'Switch scanning on'}
      </RowButton>
      {asking && (
        <IdentityDialog
          title={asking === 'stop' ? 'Stop all scanning?' : 'Switch scanning on?'}
          message={
            asking === 'stop'
              ? 'Every running scan stops at its next target (within about a minute) and queued scans are skipped. This affects every organization.'
              : 'New scans can start again for every organization. Scans that were skipped are not repeated.'
          }
          submitLabel={asking === 'stop' ? 'Stop all scanning' : 'Switch on'}
          action={(identity) =>
            setEnabled.mutateAsync({ enabled: asking === 'start', ...identity })
          }
          onClose={() => setAsking(null)}
        />
      )}
    </>
  )
}
