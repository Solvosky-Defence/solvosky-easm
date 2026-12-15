import { cn } from '../../lib/cn'
import type { AlertCounts } from './api'

const LEVELS = [
  {
    key: 'critical',
    short: 'C',
    label: 'Critical',
    tone: 'border-critical/30 bg-critical/12 text-critical',
  },
  { key: 'high', short: 'H', label: 'High', tone: 'border-high/30 bg-high/12 text-high' },
  { key: 'medium', short: 'M', label: 'Medium', tone: 'border-medium/30 bg-medium/12 text-medium' },
  { key: 'low', short: 'L', label: 'Low', tone: 'border-low/30 bg-low/12 text-low' },
] as const

/**
 * Open alerts of one asset as small severity chips ("2 C", "1 H" …); only levels with alerts are shown.
 * Each chip has a full text label for screen readers and a tooltip, so colour is never the only signal.
 */
export function AlertChips({ counts }: { counts: AlertCounts | null | undefined }) {
  if (!counts) return <span className="text-muted-foreground">—</span>
  if (counts.total === 0) {
    return <span className="text-[12px] font-medium text-emerald">No open alerts</span>
  }

  return (
    <span className="flex flex-wrap gap-1">
      {LEVELS.filter((l) => counts[l.key] > 0).map((l) => (
        <span
          key={l.key}
          title={`${counts[l.key]} ${l.label}`}
          className={cn(
            'inline-flex items-center gap-1 rounded-md border px-1.5 py-0.5 text-[11px] font-semibold tabular-nums',
            l.tone,
          )}
        >
          {counts[l.key].toLocaleString('en-IN')}
          <span aria-hidden="true">{l.short}</span>
          <span className="sr-only">{l.label}</span>
        </span>
      ))}
    </span>
  )
}

/** The highest severity with open alerts, for the row's risk stripe. */
export function topSeverity(
  counts: AlertCounts | null | undefined,
): (typeof LEVELS)[number]['key'] | null {
  return LEVELS.find((l) => (counts?.[l.key] ?? 0) > 0)?.key ?? null
}
