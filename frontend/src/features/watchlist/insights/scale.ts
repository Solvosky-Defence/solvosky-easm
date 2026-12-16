/** Scales for the AssetScope insight charts (pure, unit-tested). */

/** A round top for the y axis: 1, 2, 2.5 or 5 × a power of ten, at least the max (and at least 4). */
export function niceMax(max: number): number {
  if (max <= 4) return 4
  const power = 10 ** Math.floor(Math.log10(max))
  const step = [1, 2, 2.5, 5, 10].find((m) => m * power >= max) ?? 10
  return step * power
}

/** Evenly spaced y ticks from 0 to the nice top. */
export function yTicks(max: number, count = 4): number[] {
  const top = niceMax(max)
  return Array.from({ length: count + 1 }, (_, i) => Math.round((top / count) * i))
}

/** Indexes of the x labels to show (about `count`, always the first and the last). */
export function xLabelIndexes(length: number, count = 5): number[] {
  if (length <= count) return Array.from({ length }, (_, i) => i)
  const step = (length - 1) / (count - 1)
  return [...new Set(Array.from({ length: count }, (_, i) => Math.round(i * step)))]
}

const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']

/** "16 Dec" from "2026-12-16". */
export function shortDay(isoDay: string): string {
  const [, month, day] = isoDay.split('-')
  return `${Number(day)} ${MONTHS[Number(month) - 1] ?? ''}`
}

/** Smooth path through points (monotone-ish Catmull-Rom, clamped so it never dips below the floor). */
export function smoothLine(points: { x: number; y: number }[], floor: number): string {
  if (points.length === 0) return ''
  let d = `M${points[0]!.x.toFixed(1)},${points[0]!.y.toFixed(1)}`
  for (let i = 0; i < points.length - 1; i++) {
    const p0 = points[i - 1] ?? points[i]!
    const p1 = points[i]!
    const p2 = points[i + 1]!
    const p3 = points[i + 2] ?? p2
    const c1y = Math.min(floor, p1.y + (p2.y - p0.y) / 6)
    const c2y = Math.min(floor, p2.y - (p3.y - p1.y) / 6)
    d += ` C${(p1.x + (p2.x - p0.x) / 6).toFixed(1)},${c1y.toFixed(1)} ${(p2.x - (p3.x - p1.x) / 6).toFixed(1)},${c2y.toFixed(1)} ${p2.x.toFixed(1)},${p2.y.toFixed(1)}`
  }
  return d
}
