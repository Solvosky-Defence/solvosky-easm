import { cn } from '../../lib/cn'
import { WATCH_LIST_GROUPS } from './groups'
import type { WatchListGroup } from './groups'

/** One tab per identifier kind, with the number of identifiers in it. */
export function GroupTabs({
  active,
  counts,
  onChange,
}: {
  active: WatchListGroup
  counts: Record<string, number> | undefined
  onChange: (group: WatchListGroup) => void
}) {
  return (
    <div
      role="tablist"
      aria-label="Identifier types"
      className="flex gap-1.5 overflow-x-auto py-0.5"
    >
      {WATCH_LIST_GROUPS.map((g) => {
        const selected = g.key === active
        return (
          <button
            key={g.key}
            type="button"
            role="tab"
            aria-selected={selected}
            aria-label={`${g.label} (${(counts?.[g.key] ?? 0).toLocaleString('en-IN')})`}
            onClick={() => onChange(g.key)}
            className={cn(
              'flex shrink-0 items-center gap-2 rounded-lg px-3 py-1.5 text-[12.5px] font-medium transition-colors',
              selected
                ? 'bg-primary/10 text-primary'
                : 'text-muted-foreground hover:bg-accent hover:text-foreground',
            )}
          >
            {g.label}
            <span
              className={cn(
                'rounded-md px-1.5 py-0.5 text-[10.5px] font-semibold tabular-nums',
                selected ? 'bg-primary/15' : 'bg-surface-2',
              )}
            >
              {(counts?.[g.key] ?? 0).toLocaleString('en-IN')}
            </span>
          </button>
        )
      })}
    </div>
  )
}
