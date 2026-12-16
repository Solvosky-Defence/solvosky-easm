import { cn } from '../../lib/cn'
import { ROLE_CHIPS } from './member-text'

/** "All roles · Org Admin · Analyst" filter chips (the organisation has these two roles only). */
export function RoleChips({
  value,
  onChange,
}: {
  value: string | undefined
  onChange: (role: string) => void
}) {
  return (
    <div className="flex flex-wrap items-center gap-2" role="group" aria-label="Filter by role">
      {ROLE_CHIPS.map((chip) => {
        const active = (value ?? '') === chip.value
        return (
          <button
            key={chip.label}
            type="button"
            aria-pressed={active}
            onClick={() => onChange(chip.value)}
            className={cn(
              'rounded-full border px-3 py-1 text-[12.5px] font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring',
              active
                ? 'border-primary/50 bg-primary/12 text-primary'
                : 'border-border text-muted-foreground hover:bg-accent hover:text-foreground',
            )}
          >
            {chip.label}
          </button>
        )
      })}
    </div>
  )
}
