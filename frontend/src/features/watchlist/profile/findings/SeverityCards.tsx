import type { AlertCounts } from '../../api'
import type { Severity } from '../api'

const LEVELS: { key: keyof Omit<AlertCounts, 'total'>; label: Severity; color: string }[] = [
  { key: 'critical', label: 'Critical', color: 'var(--critical)' },
  { key: 'high', label: 'High', color: 'var(--high)' },
  { key: 'medium', label: 'Medium', color: 'var(--medium)' },
  { key: 'low', label: 'Low', color: 'var(--low)' },
]

/**
 * One card per severity with the open findings at that level, in its colour with a bar underneath. Clicking a card
 * shows only that severity in the list below; clicking it again shows all.
 */
export function SeverityCards({
  open,
  selected,
  onSelect,
}: {
  open: AlertCounts | undefined
  selected: string | undefined
  onSelect: (severity: Severity | undefined) => void
}) {
  return (
    <div className="grid grid-cols-2 gap-3 lg:grid-cols-4" aria-label="Open findings by severity">
      {LEVELS.map(({ key, label, color }) => {
        const count = open?.[key] ?? 0
        const active = selected === label
        return (
          <button
            key={key}
            type="button"
            aria-pressed={active}
            onClick={() => onSelect(active ? undefined : label)}
            className="panel p-4 text-left transition-all hover:-translate-y-0.5 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring motion-reduce:hover:translate-y-0"
            style={active ? { boxShadow: `0 0 0 2px ${color}` } : undefined}
          >
            <span className="block text-[13px] text-muted-foreground">{label}</span>
            <span
              className="mt-1 block font-display text-3xl font-bold tabular-nums"
              style={{ color: count > 0 ? color : 'var(--muted-foreground)' }}
            >
              {open ? count.toLocaleString('en-IN') : '—'}
            </span>
            <span
              className="mt-3 block h-1 rounded-full"
              style={{ background: color, opacity: count > 0 ? 1 : 0.3 }}
              aria-hidden="true"
            />
          </button>
        )
      })}
    </div>
  )
}
