/** Date range of the activity log as yyyy-mm-dd days (local calendar = India time for our users); '' = open end. */
export interface DateRange {
  from: string
  to: string
}

export const ANY_DATE: DateRange = { from: '', to: '' }

/** The API refuses longer ranges. */
export const MAX_RANGE_DAYS = 366

const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']
export const MONTH_NAMES = [
  'January',
  'February',
  'March',
  'April',
  'May',
  'June',
  'July',
  'August',
  'September',
  'October',
  'November',
  'December',
]
export const WEEKDAYS = ['Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa', 'Su']

const pad = (n: number) => String(n).padStart(2, '0')

/** yyyy-mm-dd of a local date (never via toISOString, which is UTC). */
export const toDay = (d: Date) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`

export function fromDay(day: string): Date {
  const [y, m, d] = day.split('-').map(Number)
  return new Date(y!, (m ?? 1) - 1, d ?? 1)
}

export function addDays(day: string, days: number): string {
  const d = fromDay(day)
  d.setDate(d.getDate() + days)
  return toDay(d)
}

/** Days from `from` to `to`, both included. */
export const spanDays = (from: string, to: string) =>
  Math.round((fromDay(to).getTime() - fromDay(from).getTime()) / 86_400_000) + 1

export interface RangePreset {
  key: string
  label: string
  range: DateRange
}

/** Quick choices, ending today. */
export function presets(today: string): RangePreset[] {
  const monthStart = `${today.slice(0, 8)}01`
  return [
    { key: 'today', label: 'Today', range: { from: today, to: today } },
    {
      key: 'yesterday',
      label: 'Yesterday',
      range: { from: addDays(today, -1), to: addDays(today, -1) },
    },
    { key: '7', label: 'Last 7 days', range: { from: addDays(today, -6), to: today } },
    { key: '30', label: 'Last 30 days', range: { from: addDays(today, -29), to: today } },
    { key: '90', label: 'Last 90 days', range: { from: addDays(today, -89), to: today } },
    { key: 'month', label: 'This month', range: { from: monthStart, to: today } },
  ]
}

const short = (day: string) => {
  const d = fromDay(day)
  return { d: d.getDate(), m: MONTHS[d.getMonth()]!, y: d.getFullYear() }
}

/** "Any date", "17 Dec 2026", "1 – 17 Dec 2026", "28 Nov – 17 Dec 2026", "28 Dec 2025 – 3 Jan 2026", "From 1 Dec 2026". */
export function rangeLabel(range: DateRange): string {
  if (!range.from && !range.to) return 'Any date'
  if (!range.to) {
    const a = short(range.from)
    return `From ${a.d} ${a.m} ${a.y}`
  }
  if (!range.from) {
    const b = short(range.to)
    return `Until ${b.d} ${b.m} ${b.y}`
  }
  const a = short(range.from)
  const b = short(range.to)
  if (range.from === range.to) return `${a.d} ${a.m} ${a.y}`
  if (a.y !== b.y) return `${a.d} ${a.m} ${a.y} – ${b.d} ${b.m} ${b.y}`
  if (a.m !== b.m) return `${a.d} ${a.m} – ${b.d} ${b.m} ${b.y}`
  return `${a.d} – ${b.d} ${b.m} ${b.y}`
}

/**
 * Next range after clicking a day: the first click starts a range, the second ends it (in either order). Ranges are
 * cut to {@link MAX_RANGE_DAYS} days.
 */
export function pickDay(range: DateRange, day: string): DateRange {
  if (!range.from || range.to) return { from: day, to: '' }
  const [from, to] = day < range.from ? [day, range.from] : [range.from, day]
  return spanDays(from, to) > MAX_RANGE_DAYS
    ? { from, to: addDays(from, MAX_RANGE_DAYS - 1) }
    : { from, to }
}

/** 42 days (6 weeks, Monday first) covering the month; days of other months are included to fill the grid. */
export function monthGrid(year: number, month: number): string[] {
  const first = new Date(year, month, 1)
  const offset = (first.getDay() + 6) % 7
  const start = new Date(year, month, 1 - offset)
  return Array.from({ length: 42 }, (_, i) => {
    const d = new Date(start)
    d.setDate(start.getDate() + i)
    return toDay(d)
  })
}

export function inRange(day: string, range: DateRange): boolean {
  return !!range.from && !!range.to && day >= range.from && day <= range.to
}
