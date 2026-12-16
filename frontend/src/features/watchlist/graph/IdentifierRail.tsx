import { cn } from '../../../lib/cn'
import type { GraphNode } from './api'
import { RISK_COLOR, riskOf, shorten } from './layout'

const SEGMENTS = ['critical', 'high', 'medium', 'low'] as const

/** Stacked severity bar of one identifier (share of its open alerts per level). */
function SeverityBar({ node }: { node: GraphNode }) {
  const total = node.alerts.total
  if (total === 0) return <div className="h-1.5 rounded-full bg-emerald/30" aria-hidden="true" />
  return (
    <div className="flex h-1.5 gap-0.5 overflow-hidden rounded-full" aria-hidden="true">
      {SEGMENTS.filter((s) => node.alerts[s] > 0).map((s) => (
        <span
          key={s}
          className="h-full rounded-full"
          style={{ width: `${(node.alerts[s] / total) * 100}%`, background: RISK_COLOR[s] }}
        />
      ))}
    </div>
  )
}

/** List of the mapped identifiers (riskiest first); choosing one shows its fan on the map. */
export function IdentifierRail({
  nodes,
  selected,
  onSelect,
}: {
  nodes: GraphNode[]
  selected: string
  onSelect: (id: string) => void
}) {
  return (
    <ul className="max-h-[460px] space-y-2 overflow-y-auto pr-1" aria-label="Assets on the map">
      {nodes.map((n) => {
        const active = n.id === selected
        return (
          <li key={n.id}>
            <button
              type="button"
              aria-pressed={active}
              onClick={() => onSelect(n.id)}
              className={cn(
                'w-full rounded-xl border px-3 py-2.5 text-left transition-all duration-300 hover:translate-x-1 motion-reduce:transition-none motion-reduce:hover:translate-x-0',
                active
                  ? 'border-primary/50 bg-primary/10 shadow-[inset_3px_0_0_0_var(--primary)]'
                  : 'border-border bg-surface hover:border-primary/30 hover:bg-accent/40',
              )}
            >
              <span className="flex items-center justify-between gap-2">
                <span className="truncate font-mono text-[12.5px] font-semibold">
                  {shorten(n.value, 30)}
                </span>
                <span
                  className="size-2 shrink-0 rounded-full"
                  style={{ background: RISK_COLOR[riskOf(n.alerts)] }}
                  aria-hidden="true"
                />
              </span>
              <span className="mt-1 mb-1.5 block text-[11px] text-muted-foreground">
                {n.childrenTotal.toLocaleString('en-IN')} found ·{' '}
                {n.alerts.total > 0
                  ? `${n.alerts.total.toLocaleString('en-IN')} open alerts`
                  : 'No open alerts'}
              </span>
              <SeverityBar node={n} />
            </button>
          </li>
        )
      })}
    </ul>
  )
}
