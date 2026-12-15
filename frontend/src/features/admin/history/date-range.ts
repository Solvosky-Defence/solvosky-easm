/**
 * Date filters of the CPanel history: the person picks India days (yyyy-mm-dd); the API gets the start and end of
 * those days as timestamps with the India offset, so "1 Jun – 30 Jun" means exactly those days in India.
 */
const IST_OFFSET = '+05:30'
const DAY = /^\d{4}-\d{2}-\d{2}$/

export interface DateRange {
  /** First day (yyyy-mm-dd), inclusive. */
  from?: string
  /** Last day (yyyy-mm-dd), inclusive. */
  to?: string
}

/** Start of an India day as an ISO timestamp, or undefined for an empty or invalid value. */
export function istStart(day: string | undefined): string | undefined {
  return day && DAY.test(day) ? `${day}T00:00:00${IST_OFFSET}` : undefined
}

/** End of an India day (last millisecond) as an ISO timestamp, or undefined for an empty or invalid value. */
export function istEnd(day: string | undefined): string | undefined {
  return day && DAY.test(day) ? `${day}T23:59:59.999${IST_OFFSET}` : undefined
}

/** The India day back from a timestamp made by istStart/istEnd (for the date inputs). */
export function dayOf(value: string | undefined): string | undefined {
  return value && DAY.test(value.slice(0, 10)) ? value.slice(0, 10) : undefined
}

/** API parameters `from` / `to` for a range; a "to" before "from" is swapped so the range is never empty by mistake. */
export function rangeParams(range: DateRange): { from?: string; to?: string } {
  const [first, last] =
    range.from && range.to && range.to < range.from
      ? [range.to, range.from]
      : [range.from, range.to]
  return { from: istStart(first), to: istEnd(last) }
}
