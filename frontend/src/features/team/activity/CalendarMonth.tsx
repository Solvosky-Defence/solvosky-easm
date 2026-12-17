import { ChevronLeft, ChevronRight } from 'lucide-react'
import { cn } from '../../../lib/cn'
import { fromDay, inRange, MONTH_NAMES, monthGrid, WEEKDAYS } from './date-range'
import type { DateRange } from './date-range'

/** One month (Monday first) where a range is picked; days after `today` cannot be chosen. */
export function CalendarMonth({
  year,
  month,
  range,
  today,
  onMonth,
  onPick,
}: {
  year: number
  month: number
  range: DateRange
  today: string
  onMonth: (year: number, month: number) => void
  onPick: (day: string) => void
}) {
  const days = monthGrid(year, month)
  const isLatest =
    year > fromDay(today).getFullYear() ||
    (year === fromDay(today).getFullYear() && month >= fromDay(today).getMonth())
  const step = (delta: number) => {
    const d = new Date(year, month + delta, 1)
    onMonth(d.getFullYear(), d.getMonth())
  }

  return (
    <div className="w-64">
      <div className="mb-2 flex items-center justify-between">
        <button
          type="button"
          aria-label="Previous month"
          onClick={() => step(-1)}
          className="grid size-8 place-items-center rounded-md hover:bg-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
        >
          <ChevronLeft className="size-4" aria-hidden="true" />
        </button>
        <span className="text-[13px] font-semibold" aria-live="polite">
          {MONTH_NAMES[month]} {year}
        </span>
        <button
          type="button"
          aria-label="Next month"
          disabled={isLatest}
          onClick={() => step(1)}
          className="grid size-8 place-items-center rounded-md hover:bg-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:opacity-30"
        >
          <ChevronRight className="size-4" aria-hidden="true" />
        </button>
      </div>
      <div
        className="grid grid-cols-7 gap-y-1 text-center"
        role="grid"
        aria-label={`${MONTH_NAMES[month]} ${year}`}
      >
        {WEEKDAYS.map((w) => (
          <span
            key={w}
            className="pb-1 text-[10.5px] font-semibold uppercase text-muted-foreground"
            aria-hidden="true"
          >
            {w}
          </span>
        ))}
        {days.map((day) => {
          const date = fromDay(day)
          const outside = date.getMonth() !== month
          const future = day > today
          const edge = day === range.from || day === range.to
          const between = inRange(day, range) && !edge
          return (
            <button
              key={day}
              type="button"
              disabled={future}
              aria-pressed={edge || between}
              aria-label={`${date.getDate()} ${MONTH_NAMES[date.getMonth()]} ${date.getFullYear()}`}
              onClick={() => onPick(day)}
              className={cn(
                'mx-auto grid size-8 place-items-center rounded-md text-[12.5px] tabular-nums transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:cursor-not-allowed disabled:opacity-25',
                outside && 'text-muted-foreground/60',
                between && 'rounded-none bg-primary/12 text-foreground',
                edge && 'bg-primary font-semibold text-primary-foreground',
                !edge && !between && !future && 'hover:bg-accent',
                day === today && !edge && 'ring-1 ring-primary/50',
              )}
            >
              {date.getDate()}
            </button>
          )
        })}
      </div>
    </div>
  )
}
