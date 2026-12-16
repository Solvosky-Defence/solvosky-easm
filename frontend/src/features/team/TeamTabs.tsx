import { Activity, Users } from 'lucide-react'
import { cn } from '../../lib/cn'

export type TeamTab = 'members' | 'activity'

const TABS = [
  { key: 'members', label: 'Members' },
  { key: 'activity', label: 'Activity' },
] as const

/** Members and Activity tabs of the Users page. */
export function TeamTabs({
  value,
  onChange,
}: {
  value: TeamTab
  onChange: (tab: TeamTab) => void
}) {
  return (
    <div role="tablist" aria-label="Users" className="flex gap-2 border-b border-border pb-3">
      {TABS.map(({ key, label }) => {
        const active = value === key
        return (
          <button
            key={key}
            type="button"
            role="tab"
            id={`team-tab-${key}`}
            aria-selected={active}
            aria-controls={`team-panel-${key}`}
            onClick={() => onChange(key)}
            className={cn(
              'inline-flex items-center gap-2 rounded-lg border px-3 py-1.5 text-[13px] font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring',
              active
                ? 'border-primary/40 bg-primary/10 text-primary'
                : 'border-transparent text-muted-foreground hover:bg-accent hover:text-foreground',
            )}
          >
            {key === 'members' ? (
              <Users className="size-3.5" aria-hidden="true" />
            ) : (
              <Activity className="size-3.5" aria-hidden="true" />
            )}
            {label}
          </button>
        )
      })}
    </div>
  )
}
