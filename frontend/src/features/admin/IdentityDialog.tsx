import { useState } from 'react'
import type { ReactNode } from 'react'
import { apiMessage } from './format'
import { Field, fieldClass, Modal } from './ui'

export interface Identity {
  password: string
  code?: string
}

/**
 * Asks for the password and authenticator code again before a sensitive action (SRS FR-AUTH-12). The action runs
 * with them; the dialog stays open with the reason when it fails, and the used code is cleared.
 */
export function IdentityDialog({
  title,
  message,
  submitLabel,
  action,
  check,
  onClose,
  children,
}: {
  title: string
  message: ReactNode
  submitLabel: string
  action: (identity: Identity) => Promise<unknown>
  /** Checks the fields in `children`; returns the problem or null. */
  check?: () => string | null
  onClose: () => void
  children?: ReactNode
}) {
  const [password, setPassword] = useState('')
  const [code, setCode] = useState('')
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const submit = async () => {
    if (pending) return
    const problem = check?.() ?? (password ? null : 'Enter your password.')
    if (problem) return setError(problem)
    setError(null)
    setPending(true)
    try {
      await action({ password, code: code.trim() || undefined })
    } catch (e) {
      setCode('')
      setError(apiMessage(e))
      setPending(false)
      return
    }
    onClose()
  }

  return (
    <Modal
      title={title}
      onClose={onClose}
      onSubmit={() => void submit()}
      submitLabel={pending ? 'Checking…' : submitLabel}
      error={error}
    >
      <p className="text-sm leading-relaxed text-muted-foreground">{message}</p>
      {children}
      <div className="grid gap-3 sm:grid-cols-2">
        <Field label="Your password">
          <input
            type="password"
            autoComplete="current-password"
            autoFocus={!children}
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
