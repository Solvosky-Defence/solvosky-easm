import { cn } from '../../../lib/cn'
import { TREND_RANGES } from './api'
import type { TrendDays } from './api'

/** 7D / 30D / 90D switch for the trend lines and charts. */
export function RangeSwitch({
  days,
  onDays,
}: {
  days: TrendDays
  onDays: (days: TrendDays) => void
}) {
  return (
    <div
      role="radiogroup"
      aria-label="Trend range"
      className="inline-flex rounded-lg border border-border bg-surface p-0.5"
    >
      {TREND_RANGES.map((r) => (
        <button
          key={r.days}
          type="button"
          role="radio"
          aria-checked={days === r.days}
          title={r.name}
          onClick={() => onDays(r.days)}
          className={cn(
            'rounded-md px-3 py-1 text-[12px] font-semibold transition-colors',
            days === r.days
              ? 'bg-primary text-primary-foreground'
              : 'text-muted-foreground hover:text-foreground',
          )}
        >
          {r.label}
        </button>
      ))}
    </div>
  )
}
