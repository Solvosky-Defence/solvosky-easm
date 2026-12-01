import { Check, LoaderCircle } from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import { useState } from 'react'
import type { InputHTMLAttributes, ReactNode } from 'react'
import { cn } from '../../lib/cn'
import { inputClass, PASSWORD_MIN_LENGTH, PASSWORD_RULES } from './auth-helpers'

// Form building blocks shared by the sign-in, activation and password-reset pages (brand sign-in design).

export function IconInput({
  icon: Icon,
  trailing,
  className,
  ...props
}: InputHTMLAttributes<HTMLInputElement> & { icon: LucideIcon; trailing?: ReactNode }) {
  return (
    <div className="relative">
      <Icon
        className="pointer-events-none absolute left-4 top-1/2 size-5 -translate-y-1/2 text-muted-foreground"
        aria-hidden="true"
        strokeWidth={1.75}
      />
      <input
        className={cn(inputClass, 'pl-12', trailing ? 'pr-12' : undefined, className)}
        {...props}
      />
      {trailing}
    </div>
  )
}

export function Field({
  label,
  children,
  hint,
}: {
  label: string
  children: ReactNode
  hint?: ReactNode
}) {
  return (
    <label className="block space-y-1.5">
      <span className="text-xs font-medium">{label}</span>
      {children}
      {hint}
    </label>
  )
}

export function ErrorBox({ message }: { message: string | null }) {
  if (!message) return null
  return (
    <p
      role="alert"
      className="rounded-lg border border-critical/30 bg-critical/10 px-3 py-2 text-xs text-critical"
    >
      {message}
    </p>
  )
}

export function SubmitButton({
  busy,
  children,
  disabled,
}: {
  busy: boolean
  children: ReactNode
  disabled?: boolean
}) {
  return (
    <button
      type="submit"
      disabled={busy || disabled}
      className="flex h-12 w-full items-center justify-center gap-2 rounded-xl bg-gradient-to-b from-[#e8262e] to-[#b3121a] text-[16px] font-semibold text-white shadow-[0_10px_24px_-10px_rgba(200,22,30,0.8)] transition hover:brightness-110 focus-visible:outline-none focus-visible:ring-4 focus-visible:ring-primary/25 disabled:cursor-not-allowed disabled:opacity-55"
    >
      {busy && <LoaderCircle className="size-4 animate-spin" aria-hidden="true" />}
      {children}
    </button>
  )
}

/**
 * New password + confirmation with the password rules (activation and password reset). The server checks the full
 * policy again (common and breached passwords, email/organisation name).
 */
export function NewPasswordFields({
  password,
  confirm,
  onPassword,
  onConfirm,
  autoFocus,
}: {
  password: string
  confirm: string
  onPassword: (value: string) => void
  onConfirm: (value: string) => void
  autoFocus?: boolean
}) {
  const [show, setShow] = useState(false)
  const tooShort = [...password].length < PASSWORD_MIN_LENGTH
  const mismatch = confirm.length > 0 && confirm !== password

  return (
    <>
      <Field label="New password">
        <input
          className={inputClass}
          type={show ? 'text' : 'password'}
          autoComplete="new-password"
          required
          maxLength={128}
          autoFocus={autoFocus}
          value={password}
          onChange={(e) => onPassword(e.target.value)}
        />
      </Field>
      <Field
        label="Confirm new password"
        hint={
          mismatch && <span className="text-xs text-critical">The passwords do not match.</span>
        }
      >
        <input
          className={inputClass}
          type={show ? 'text' : 'password'}
          autoComplete="new-password"
          required
          maxLength={128}
          value={confirm}
          onChange={(e) => onConfirm(e.target.value)}
        />
      </Field>

      <label className="flex items-center gap-2 text-xs text-muted-foreground">
        <input
          type="checkbox"
          className="accent-primary"
          checked={show}
          onChange={(e) => setShow(e.target.checked)}
        />
        Show passwords
      </label>

      <ul className="space-y-1 rounded-lg border border-border bg-surface-2 p-3 text-xs text-muted-foreground">
        {PASSWORD_RULES.map((rule, i) => (
          <li key={rule} className="flex gap-2">
            <Check
              className={cn(
                'mt-0.5 size-3.5 shrink-0',
                i === 0 && !tooShort ? 'text-emerald' : 'text-muted-foreground/50',
              )}
              aria-hidden="true"
            />
            {rule}
          </li>
        ))}
      </ul>
    </>
  )
}
