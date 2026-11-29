import type { ReactNode } from 'react'
import { cn } from '../../lib/cn'

export type BadgeTone =
  'neutral' | 'info' | 'success' | 'warning' | 'danger' | 'critical' | 'high' | 'medium' | 'low'

const tones: Record<BadgeTone, { box: string; dot: string }> = {
  neutral: { box: 'border-border bg-muted text-muted-foreground', dot: 'bg-muted-foreground' },
  info: { box: 'border-info/30 bg-info/12 text-info', dot: 'bg-info' },
  success: { box: 'border-emerald/30 bg-emerald/12 text-emerald', dot: 'bg-emerald' },
  warning: { box: 'border-amber/30 bg-amber/12 text-amber', dot: 'bg-amber' },
  danger: { box: 'border-critical/30 bg-critical/12 text-critical', dot: 'bg-critical' },
  critical: { box: 'border-critical/30 bg-critical/12 text-critical', dot: 'bg-critical' },
  high: { box: 'border-high/30 bg-high/12 text-high', dot: 'bg-high' },
  medium: { box: 'border-medium/30 bg-medium/12 text-medium', dot: 'bg-medium' },
  low: { box: 'border-low/30 bg-low/12 text-low', dot: 'bg-low' },
}

/** Small label / risk pill. Always contains text – colour is never the only signal (SRS FR-UI-06). */
export function Badge({
  tone = 'neutral',
  dot = false,
  className,
  children,
}: {
  tone?: BadgeTone
  /** Shows a coloured dot before the text (risk pills). */
  dot?: boolean
  className?: string
  children: ReactNode
}) {
  const style = tones[tone]
  return (
    <span
      className={cn(
        'inline-flex items-center gap-1.5 rounded-md border px-1.5 py-0.5 text-[10px] font-semibold uppercase tracking-[0.08em]',
        style.box,
        className,
      )}
    >
      {dot && <span className={cn('size-1.5 rounded-full', style.dot)} aria-hidden="true" />}
      {children}
    </span>
  )
}

/** Maps an API severity string to a badge tone. Unknown values stay neutral. */
export function severityTone(severity: string | undefined): BadgeTone {
  switch (severity?.toLowerCase()) {
    case 'critical':
      return 'critical'
    case 'high':
      return 'high'
    case 'medium':
      return 'medium'
    case 'low':
      return 'low'
    case 'info':
    case 'informational':
      return 'info'
    default:
      return 'neutral'
  }
}
