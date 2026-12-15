import { CalendarRange, X } from 'lucide-react'
import { todayIso } from '../format'
import type { DateRange } from './date-range'

const inputClass =
  'h-8 rounded-lg border border-input bg-surface px-2 text-[12px] tabular-nums focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20'

/** "From – To" India-day filter for CPanel history tables. Empty = all dates. */
export function DateRangeFilter({
  value,
  onChange,
}: {
  value: DateRange
  onChange: (range: DateRange) => void
}) {
  const today = todayIso()
  return (
    <div className="flex flex-wrap items-center gap-1.5" role="group" aria-label="Date range">
      <CalendarRange className="size-4 text-muted-foreground" aria-hidden="true" />
      <input
        type="date"
        aria-label="From date"
        className={inputClass}
        value={value.from ?? ''}
        max={value.to || today}
        onChange={(e) => onChange({ ...value, from: e.target.value || undefined })}
      />
      <span className="text-[12px] text-muted-foreground">to</span>
      <input
        type="date"
        aria-label="To date"
        className={inputClass}
        value={value.to ?? ''}
        min={value.from}
        max={today}
        onChange={(e) => onChange({ ...value, to: e.target.value || undefined })}
      />
      {(value.from || value.to) && (
        <button
          type="button"
          className="inline-flex size-7 items-center justify-center rounded-md text-muted-foreground hover:bg-surface-2 hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40"
          aria-label="Clear dates"
          onClick={() => onChange({})}
        >
          <X className="size-3.5" aria-hidden="true" />
        </button>
      )}
    </div>
  )
}
