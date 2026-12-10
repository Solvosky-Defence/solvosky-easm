import { Power, PowerOff } from 'lucide-react'
import { useState } from 'react'
import { useSetScanningEnabled } from './api'
import { apiMessage } from './format'
import { Field, fieldClass, Modal, RowButton } from './ui'

/** Stops or restarts all scanning. Both directions ask who you are again (SRS FR-AUTH-12). */
export function KillSwitchButton({ enabled, disabled }: { enabled: boolean; disabled?: boolean }) {
  const [open, setOpen] = useState(false)

  return (
    <>
      <RowButton
        tone={enabled ? 'danger' : 'primary'}
        disabled={disabled}
        onClick={() => setOpen(true)}
      >
        {enabled ? (
          <PowerOff className="size-3.5" aria-hidden="true" />
        ) : (
          <Power className="size-3.5" aria-hidden="true" />
        )}
        {enabled ? 'Stop all scanning' : 'Switch scanning on'}
      </RowButton>
      {open && <KillSwitchDialog stop={enabled} onClose={() => setOpen(false)} />}
    </>
  )
}

function KillSwitchDialog({ stop, onClose }: { stop: boolean; onClose: () => void }) {
  const setEnabled = useSetScanningEnabled()
  const [password, setPassword] = useState('')
  const [code, setCode] = useState('')
  const [error, setError] = useState<string | null>(null)

  const submit = () => {
    if (setEnabled.isPending) return
    if (!password) return setError('Enter your password.')
    setError(null)
    setEnabled.mutate(
      { enabled: !stop, password, code: code.trim() || undefined },
      {
        onSuccess: onClose,
        onError: (e) => {
          setCode('')
          setError(apiMessage(e))
        },
      },
    )
  }

  return (
    <Modal
      title={stop ? 'Stop all scanning?' : 'Switch scanning on?'}
      onClose={onClose}
      onSubmit={submit}
      submitLabel={setEnabled.isPending ? 'Checking…' : stop ? 'Stop all scanning' : 'Switch on'}
      error={error}
    >
      <p className="text-sm leading-relaxed text-muted-foreground">
        {stop
          ? 'Every running scan stops at its next target (within about a minute) and queued scans are skipped. This affects every organization.'
          : 'New scans can start again for every organization. Scans that were skipped are not repeated.'}
      </p>
      <div className="grid gap-3 sm:grid-cols-2">
        <Field label="Your password">
          <input
            type="password"
            autoComplete="current-password"
            autoFocus
            className={fieldClass}
            value={password}
            maxLength={1024}
            onChange={(e) => setPassword(e.target.value)}
          />
        </Field>
        <Field label="Authenticator code" hint="A fresh code: each one works only once.">
          <input
            inputMode="numeric"
            autoComplete="one-time-code"
            className={fieldClass}
            value={code}
            maxLength={7}
            onChange={(e) => setCode(e.target.value)}
          />
        </Field>
      </div>
    </Modal>
  )
}
