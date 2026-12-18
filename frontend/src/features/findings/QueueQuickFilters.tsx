import { UserCheck, UserX } from 'lucide-react'
import { cn } from '../../lib/cn'
import { ASSIGNED_TO_ME, UNASSIGNED } from './queue-options'

const CHIP =
  'inline-flex items-center gap-1.5 rounded-full border px-3 py-1 text-[12.5px] font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring'

/** "Assigned to me" and "Unassigned" toggles with their open counts; clicking the active one shows everyone. */
export function QueueQuickFilters({
  assignee,
  mine,
  unassigned,
  onChange,
}: {
  assignee: string | undefined
  mine: number | undefined
  unassigned: number | undefined
  onChange: (value: string) => void
}) {
  const chips = [
    { value: ASSIGNED_TO_ME, label: 'Assigned to me', count: mine },
    { value: UNASSIGNED, label: 'Unassigned', count: unassigned },
  ]
  return (
    <div className="flex flex-wrap items-center gap-2" aria-label="Quick filters">
      {chips.map(({ value, label, count }) => {
        const active = assignee === value
        return (
          <button
            key={value}
            type="button"
            aria-pressed={active}
            onClick={() => onChange(active ? '' : value)}
            className={cn(
              CHIP,
              active
                ? 'border-primary bg-primary/12 text-primary'
                : 'border-border text-muted-foreground hover:bg-accent hover:text-foreground',
            )}
          >
            {value === ASSIGNED_TO_ME ? (
              <UserCheck className="size-3.5" aria-hidden="true" />
            ) : (
              <UserX className="size-3.5" aria-hidden="true" />
            )}
            {label}
            {/* The space stays outside the span: a span's leading space is dropped from the button's accessible name. */}
            {count !== undefined && (
              <>
                {' · '}
                <span className="tabular-nums">{count} open</span>
              </>
            )}
          </button>
        )
      })}
    </div>
  )
}
