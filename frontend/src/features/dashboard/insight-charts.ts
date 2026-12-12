import type { ChangeDay, SurfaceChange } from './insights-api'
import type { SeverityCounts } from './overview-api'
import { SEVERITIES } from './severity'
import type { SeverityKey } from './severity'

const DAY_MS = 86_400_000
const IST_MS = 330 * 60_000 // India time (+5:30), the day the backend counts in

/** Width (percent) of a renewal bar: the days left on a scale of <scale> days, 0 when expired. */
export function runwayWidth(daysLeft: number, scale: number): number {
  if (scale <= 0) return 0
  return Math.min(1, Math.max(0, daysLeft / scale)) * 100
}

/** Width (percent of the chart) of each severity segment of a host's bar, on a scale of <maxTotal> findings. */
export function barSegments(
  counts: SeverityCounts,
  maxTotal: number,
): { key: SeverityKey; width: number }[] {
  if (maxTotal <= 0) return []
  return SEVERITIES.filter((s) => counts[s.key] > 0).map((s) => ({
    key: s.key,
    width: (counts[s.key] / maxTotal) * 100,
  }))
}

const STEPS = [1, 1.2, 1.6, 2, 2.4, 3.2, 4, 6, 8, 10] // each splits into 4 whole ticks at its power of ten

/** A round top for a count axis just above <value>, so the bars fill most of the chart. */
export function chartMax(value: number): number {
  if (value <= 4) return 4
  const power = 10 ** Math.floor(Math.log10(value))
  const step = STEPS.find((m) => m * power >= value) ?? 10
  return Math.max(4, Math.round(step * power))
}

/** Five evenly spaced axis values from 0 to <max>. */
export function axisTicks(max: number): number[] {
  return [0, 1, 2, 3, 4].map((i) => Math.round((max * i) / 4))
}

/** Whole percent of <part> in <total>, 0 when the total is 0. */
export function percentOf(part: number, total: number): number {
  return total > 0 ? Math.round((part / total) * 100) : 0
}

/** One arc of a ring chart: where it starts and its length along the ring (fractions of the whole circle). */
export interface RingSegment {
  index: number
  start: number
  length: number
}

/** Arcs for the values with a small <gap> (fraction of the circle) between them; empty when all are zero. */
export function ringSegments(values: number[], gap = 0.02): RingSegment[] {
  const total = values.reduce((sum, v) => sum + Math.max(0, v), 0)
  if (total === 0) return []
  const parts = values.filter((v) => v > 0).length
  const room = parts > 1 ? 1 - gap * parts : 1
  let start = 0
  return values.flatMap((value, index) => {
    if (value <= 0) return []
    const length = (value / total) * room
    const segment = { index, start, length }
    start += length + (parts > 1 ? gap : 0)
    return [segment]
  })
}

/** A short weekday and date for a day ("Sat 12"). */
export function shortDay(day: string): string {
  const date = new Date(`${day}T00:00:00Z`)
  return date.toLocaleDateString('en-IN', { weekday: 'short', day: 'numeric', timeZone: 'UTC' })
}

const istDay = (ms: number) => new Date(ms + IST_MS).toISOString().slice(0, 10)

/**
 * The last 7 days built from the latest changes, for when the server does not send per-day numbers (an older API):
 * each change counts on its India-time day as found (by severity) or fixed.
 */
export function daysFromChanges(changes: SurfaceChange[], now: Date = new Date()): ChangeDay[] {
  const today = Date.parse(`${istDay(now.getTime())}T00:00:00Z`)
  const days: ChangeDay[] = Array.from({ length: 7 }, (_, i) => ({
    day: new Date(today - (6 - i) * DAY_MS).toISOString().slice(0, 10),
    found: { critical: 0, high: 0, medium: 0, low: 0, total: 0 },
    fixed: 0,
  }))
  for (const change of changes) {
    const at = Date.parse(change.at)
    if (Number.isNaN(at)) continue
    const day = days.find((d) => d.day === istDay(at))
    if (!day) continue
    if (change.fixed) {
      day.fixed += 1
      continue
    }
    const severity = SEVERITIES.find((s) => s.label === change.severity)
    if (!severity) continue
    day.found[severity.key] += 1
    day.found.total += 1
  }
  return days
}
