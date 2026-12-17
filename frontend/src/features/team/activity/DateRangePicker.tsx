import { CalendarDays, ChevronDown, X } from 'lucide-react'
import { useState } from 'react'
import { cn } from '../../../lib/cn'
import { usePopover } from '../../../lib/use-popover'
import { CalendarMonth } from './CalendarMonth'
import { ANY_DATE, fromDay, pickDay, presets, rangeLabel, toDay } from './date-range'
import type { DateRange } from './date-range'

/**
 * "Any date" / "1 – 17 Dec 2026" button that opens quick ranges and a month calendar under it. Click a first and a
 * last day (or a quick range), then Apply. Future days cannot be chosen; ranges are at most 366 days.
 */
export function DateRangePicker({
  value,
  onChange,
  today = toDay(new Date()),
}: {
  value: DateRange
  onChange: (range: DateRange) => void
  /** Injected in tests. */
  today?: string
}) {
  const { open, setOpen, ref } = usePopover()
  const [draft, setDraft] = useState<DateRange>(value)
  const start = fromDay(value.to || value.from || today)
  const [view, setView] = useState({ year: start.getFullYear(), month: start.getMonth() })
  const active = !!(value.from || value.to)

  function toggle() {
    if (!open) {
      setDraft(value)
      const shown = fromDay(value.to || value.from || today)
      setView({ year: shown.getFullYear(), month: shown.getMonth() })
    }
    setOpen(!open)
  }

  function apply(range: DateRange) {
    onChange(range.from && !range.to ? { from: range.from, to: range.from } : range)
    setOpen(false)
  }

  return (
    <div ref={ref} className="relative">
      <button
        type="button"
        aria-haspopup="dialog"
        aria-expanded={open}
        aria-label={`Date range: ${rangeLabel(value)}`}
        onClick={toggle}
        className={cn(
          'flex h-10 w-full min-w-52 items-center gap-2 rounded-lg border bg-surface px-3 text-left text-[13px] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring',
          active ? 'border-primary/50 pr-14 text-foreground' : 'border-border',
        )}
      >
        <CalendarDays className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
        <span className="min-w-0 flex-1 truncate">{rangeLabel(value)}</span>
        <ChevronDown className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
      </button>
      {active && (
        <button
          type="button"
          aria-label="Clear dates"
          onClick={() => onChange(ANY_DATE)}
          className="absolute right-8 top-1/2 grid size-6 -translate-y-1/2 place-items-center rounded text-muted-foreground hover:bg-accent hover:text-foreground"
        >
          <X className="size-3.5" aria-hidden="true" />
        </button>
      )}

      {open && (
        <div
          role="dialog"
          aria-label="Choose dates"
          className="absolute right-0 z-30 mt-1 flex gap-3 rounded-xl border border-border bg-surface p-3 shadow-2xl"
        >
          <ul className="w-36 space-y-0.5 border-r border-border pr-3" aria-label="Quick ranges">
            {presets(today).map((p) => {
              const chosen = p.range.from === draft.from && p.range.to === draft.to
              return (
                <li key={p.key}>
                  <button
                    type="button"
                    onClick={() => apply(p.range)}
                    className={cn(
                      'w-full rounded-md px-2.5 py-1.5 text-left text-[12.5px] hover:bg-accent',
                      chosen && 'bg-primary/10 font-semibold text-primary',
                    )}
                  >
                    {p.label}
                  </button>
                </li>
              )
            })}
          </ul>
          <div>
            <CalendarMonth
              year={view.year}
              month={view.month}
              range={draft}
              today={today}
              onMonth={(year, month) => setView({ year, month })}
              onPick={(day) => setDraft((d) => pickDay(d, day))}
            />
            <div className="mt-3 flex items-center justify-between gap-2 border-t border-border pt-3">
              <span className="text-[12px] text-muted-foreground" aria-live="polite">
                {draft.from && !draft.to ? 'Pick the last day' : rangeLabel(draft)}
              </span>
              <span className="flex gap-1.5">
                <button
                  type="button"
                  onClick={() => apply(ANY_DATE)}
                  className="rounded-md px-2.5 py-1.5 text-[12px] font-medium text-muted-foreground hover:bg-accent hover:text-foreground"
                >
                  Clear
                </button>
                <button
                  type="button"
                  disabled={!draft.from}
                  onClick={() => apply(draft)}
                  className="rounded-md bg-primary px-3 py-1.5 text-[12px] font-semibold text-primary-foreground hover:bg-primary/90 disabled:opacity-50"
                >
                  Apply
                </button>
              </span>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
