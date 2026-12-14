import { X } from 'lucide-react'
import { useEffect, useId, useRef } from 'react'
import type { ButtonHTMLAttributes, ReactNode } from 'react'
import { Badge } from '../../components/ui/Badge'
import { Tooltip } from '../../components/ui/Tooltip'
import type { BadgeTone } from '../../components/ui/Badge'
import { cn } from '../../lib/cn'
import { initials } from './format'

// Building blocks for the CPanel pages (layout taken from the Solvosky ASM Control Center reference,
// colours from the SolvoSky brand tokens).

export function AdminHeading({
  eyebrow = 'Platform administration',
  title,
  description,
  actions,
}: {
  eyebrow?: string
  title: ReactNode
  description?: ReactNode
  actions?: ReactNode
}) {
  return (
    <div className="mb-6 flex flex-wrap items-end justify-between gap-4">
      <div className="min-w-0">
        <p className="text-[11px] font-bold uppercase tracking-[0.16em] text-primary">{eyebrow}</p>
        <h1 className="mt-1.5 font-display text-[28px] font-bold leading-tight tracking-tight">
          {title}
        </h1>
        {description && <p className="mt-1.5 text-sm text-muted-foreground">{description}</p>}
      </div>
      {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
    </div>
  )
}

const STATUS_TONES: Record<string, BadgeTone> = {
  active: 'success',
  verified: 'success',
  'taken down': 'success',
  trial: 'warning',
  invited: 'info',
  'setting up': 'info',
  pending: 'warning',
  'in review': 'warning',
  'submitted to host': 'info',
  paused: 'neutral',
  suspended: 'danger',
  expired: 'danger',
  rejected: 'danger',
  critical: 'critical',
  high: 'high',
  medium: 'medium',
  low: 'low',
  enabled: 'success',
  succeeded: 'success',
  partial: 'warning',
  queued: 'info',
  running: 'info',
  failed: 'danger',
  cancelled: 'neutral',
  skipped: 'neutral',
  retrying: 'warning',
  stopping: 'warning',
}

/** Status / priority pill. The text always carries the meaning; colour only supports it. */
export function StatusBadge({ status, className }: { status: string; className?: string }) {
  return (
    <Badge
      tone={STATUS_TONES[status.toLowerCase()] ?? 'neutral'}
      dot
      className={cn(
        'rounded-full px-2.5 py-1 text-[11.5px] font-medium normal-case tracking-normal',
        className,
      )}
    >
      {status}
    </Badge>
  )
}

export function PlanPill({ plan }: { plan: string }) {
  const tone =
    plan === 'Enterprise'
      ? 'border-violet/35 bg-violet/12 text-violet'
      : plan === 'Professional'
        ? 'border-primary/35 bg-primary/10 text-primary'
        : 'border-emerald/35 bg-emerald/12 text-emerald'
  return (
    <span
      className={cn('inline-flex rounded-full border px-2.5 py-0.5 text-[12px] font-medium', tone)}
    >
      {plan}
    </span>
  )
}

export function OrgCell({ name, detail }: { name: string; detail?: ReactNode }) {
  return (
    <div className="flex min-w-0 items-center gap-2.5">
      <span className="grid size-8 shrink-0 place-items-center rounded-lg bg-primary/12 text-[11px] font-bold text-primary">
        {initials(name)}
      </span>
      <span className="min-w-0">
        <span className="block truncate font-semibold">{name}</span>
        {detail && (
          <span className="block truncate text-[11px] text-muted-foreground">{detail}</span>
        )}
      </span>
    </div>
  )
}

/** Two-line cell: main value and a small grey line under it. */
export function Stacked({ main, sub, mono }: { main: ReactNode; sub?: ReactNode; mono?: boolean }) {
  return (
    <div className="min-w-0">
      <span className={cn('block truncate', mono && 'font-mono text-[12px]')}>{main}</span>
      {sub && (
        <span className="mt-0.5 block truncate text-[11px] text-muted-foreground">{sub}</span>
      )}
    </div>
  )
}

/** Small rounded action button used in table rows. */
export function RowButton({
  className,
  tone = 'default',
  type = 'button',
  ...props
}: ButtonHTMLAttributes<HTMLButtonElement> & { tone?: 'default' | 'primary' | 'danger' }) {
  return (
    <button
      type={type}
      className={cn(
        'inline-flex h-8 shrink-0 items-center gap-1.5 rounded-lg border px-3.5 text-[12px] font-semibold shadow-xs transition duration-150 hover:-translate-y-px hover:shadow-md focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40 active:translate-y-0 active:shadow-xs disabled:pointer-events-none disabled:opacity-50',
        tone === 'primary' &&
          'border-primary bg-primary text-primary-foreground shadow-primary/20 hover:bg-primary/90 hover:shadow-primary/30',
        tone === 'danger' &&
          'border-critical/40 bg-surface text-critical hover:border-critical/60 hover:bg-critical/10',
        tone === 'default' &&
          'border-border bg-surface text-foreground hover:border-primary/40 hover:bg-primary/5 hover:text-primary',
        className,
      )}
      {...props}
    />
  )
}

/**
 * Round icon-only button (row actions, toolbar). Always pass an aria-label; a `title` is shown as a styled tooltip
 * on hover and keyboard focus (not the browser's plain title box).
 */
export function IconButton({
  className,
  type = 'button',
  title,
  ...props
}: ButtonHTMLAttributes<HTMLButtonElement>) {
  const button = (
    <button
      type={type}
      className={cn(
        'grid size-8 shrink-0 place-items-center rounded-lg border border-border bg-surface text-muted-foreground shadow-xs transition duration-150 hover:-translate-y-px hover:border-primary/40 hover:bg-primary/5 hover:text-primary hover:shadow-md focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40 active:translate-y-0 disabled:pointer-events-none disabled:opacity-40',
        className,
      )}
      {...props}
    />
  )
  return title ? <Tooltip label={title}>{button}</Tooltip> : button
}

export function TabBar<T extends string>({
  tabs,
  active,
  onChange,
  extra,
}: {
  tabs: { key: T; label: ReactNode }[]
  active: T
  onChange: (tab: T) => void
  extra?: ReactNode
}) {
  return (
    <div className="mb-4 flex flex-wrap items-center gap-2" role="tablist">
      {tabs.map((tab) => (
        <button
          key={tab.key}
          type="button"
          role="tab"
          aria-selected={active === tab.key}
          onClick={() => onChange(tab.key)}
          className={cn(
            'h-9 rounded-xl border px-4 text-[13px] font-semibold transition duration-150 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40',
            active === tab.key
              ? 'border-primary/40 bg-primary/12 text-primary shadow-xs'
              : 'border-border bg-surface text-muted-foreground hover:border-primary/30 hover:bg-primary/5 hover:text-foreground',
          )}
        >
          {tab.label}
        </button>
      ))}
      {extra}
    </div>
  )
}

// ── Dialog and form fields ────────────────────────────────────────────────────────────────────────────

/**
 * Modal dialog built on the native <dialog> element (focus trap, Esc to close and inert background come
 * from the browser).
 */
export function Modal({
  title,
  description,
  onClose,
  onSubmit,
  submitLabel = 'Save changes',
  error,
  wide,
  children,
}: {
  title: string
  description?: ReactNode
  onClose: () => void
  /** When set, the dialog is a form and shows Cancel / Save buttons. */
  onSubmit?: () => void
  submitLabel?: string
  error?: string | null
  wide?: boolean
  children: ReactNode
}) {
  const ref = useRef<HTMLDialogElement>(null)
  const titleId = useId()

  useEffect(() => {
    const dialog = ref.current
    if (dialog && !dialog.open) dialog.showModal()
    return () => dialog?.close()
  }, [])

  const body = (
    <>
      <div className="flex items-start justify-between gap-4 border-b border-border px-6 py-4">
        <div>
          <h2 id={titleId} className="text-lg font-bold">
            {title}
          </h2>
          {description && <p className="mt-0.5 text-xs text-muted-foreground">{description}</p>}
        </div>
        <IconButton aria-label="Close" onClick={onClose}>
          <X className="size-4" aria-hidden="true" />
        </IconButton>
      </div>
      <div className="max-h-[68vh] space-y-4 overflow-y-auto px-6 py-5">{children}</div>
      {error && (
        <p
          role="alert"
          className="mx-6 mb-3 rounded-lg border border-critical/30 bg-critical/10 px-3 py-2 text-xs text-critical"
        >
          {error}
        </p>
      )}
      {onSubmit && (
        <div className="flex justify-end gap-2 border-t border-border px-6 py-4">
          <RowButton className="h-9 px-4 text-[13px]" onClick={onClose}>
            Cancel
          </RowButton>
          <RowButton type="submit" tone="primary" className="h-9 px-5 text-[13px]">
            {submitLabel}
          </RowButton>
        </div>
      )}
    </>
  )

  return (
    <dialog
      ref={ref}
      aria-labelledby={titleId}
      onCancel={(event) => {
        event.preventDefault()
        onClose()
      }}
      className={cn(
        'dialog-pop m-auto w-[calc(100%-2rem)] rounded-2xl border border-border bg-card p-0 text-card-foreground shadow-2xl backdrop:bg-black/60 backdrop:backdrop-blur-sm',
        wide ? 'max-w-3xl' : 'max-w-xl',
      )}
    >
      {onSubmit ? (
        <form
          noValidate
          onSubmit={(event) => {
            event.preventDefault()
            onSubmit()
          }}
        >
          {body}
        </form>
      ) : (
        body
      )}
    </dialog>
  )
}

export const fieldClass =
  'h-10 w-full rounded-lg border border-input bg-surface px-3 text-sm placeholder:text-muted-foreground/70 focus:border-primary focus:outline-none focus:ring-4 focus:ring-primary/10 read-only:bg-surface-2 read-only:text-muted-foreground disabled:opacity-60'

export function Field({
  label,
  hint,
  children,
  className,
}: {
  label: string
  hint?: ReactNode
  children: ReactNode
  className?: string
}) {
  return (
    <label className={cn('block space-y-1.5', className)}>
      <span className="text-xs font-semibold">{label}</span>
      {children}
      {hint && <span className="block text-[11px] text-muted-foreground">{hint}</span>}
    </label>
  )
}

export function Help({ children }: { children: ReactNode }) {
  return <p className="text-[11px] leading-relaxed text-muted-foreground">{children}</p>
}

/** Confirmation step before a destructive or important action. */
export function ConfirmModal({
  title,
  message,
  confirmLabel,
  onConfirm,
  onClose,
}: {
  title: string
  message: ReactNode
  confirmLabel: string
  onConfirm: () => void
  onClose: () => void
}) {
  return (
    <Modal
      title={title}
      onClose={onClose}
      onSubmit={() => {
        onConfirm()
        onClose()
      }}
      submitLabel={confirmLabel}
    >
      <div className="text-sm leading-relaxed text-muted-foreground">{message}</div>
    </Modal>
  )
}
