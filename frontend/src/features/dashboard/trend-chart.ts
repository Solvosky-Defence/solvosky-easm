import type { TrendPoint } from './overview-api'

export interface ChartBox {
  width: number
  height: number
  left: number
  right: number
  top: number
  bottom: number
}

/** A "nice" top for the value axis (1, 2, 2.5, 5 or 10 times a power of ten) so tick labels are round. */
export function niceMax(value: number): number {
  if (value <= 4) return 4
  const power = 10 ** Math.floor(Math.log10(value))
  const step = [1, 2, 2.5, 5, 10].find((m) => m * power >= value) ?? 10
  return step * power
}

/** Open findings at the end of a day. */
export function openTotal(point: TrendPoint): number {
  return point.open.critical + point.open.high + point.open.medium + point.open.low
}

/** Open Critical and High findings at the end of a day. */
export function seriousTotal(point: TrendPoint): number {
  return point.open.critical + point.open.high
}

/** Screen x of a day and screen y of a value inside the box. */
export function scales(box: ChartBox, days: number, max: number) {
  const plotWidth = box.width - box.left - box.right
  const plotHeight = box.height - box.top - box.bottom
  return {
    plotWidth,
    plotHeight,
    x: (i: number) => box.left + (days <= 1 ? plotWidth / 2 : (i / (days - 1)) * plotWidth),
    y: (value: number) => box.top + plotHeight - (Math.max(0, value) / max) * plotHeight,
  }
}

/**
 * A smooth line through the points that never overshoots them (monotone cubic, Fritsch–Carlson): a flat stretch
 * stays flat and a count never looks lower or higher between two days than on either of them.
 */
export function smoothPath(points: [number, number][]): string {
  const n = points.length
  if (n === 0) return ''
  const f = (v: number) => v.toFixed(1)
  if (n === 1) return `M${f(points[0]![0])},${f(points[0]![1])}`

  const slopes: number[] = []
  for (let i = 0; i < n - 1; i++) {
    const [x0, y0] = points[i]!
    const [x1, y1] = points[i + 1]!
    slopes.push((y1 - y0) / (x1 - x0))
  }
  const tangents = points.map((_, i) => {
    if (i === 0) return slopes[0]!
    if (i === n - 1) return slopes[n - 2]!
    const a = slopes[i - 1]!
    const b = slopes[i]!
    return a * b <= 0 ? 0 : (2 * a * b) / (a + b) // harmonic mean keeps the curve monotone
  })

  let d = `M${f(points[0]![0])},${f(points[0]![1])}`
  for (let i = 0; i < n - 1; i++) {
    const [x0, y0] = points[i]!
    const [x1, y1] = points[i + 1]!
    const dx = (x1 - x0) / 3
    d += ` C${f(x0 + dx)},${f(y0 + tangents[i]! * dx)} ${f(x1 - dx)},${f(y1 - tangents[i + 1]! * dx)} ${f(x1)},${f(y1)}`
  }
  return d
}

/** The smooth line of a series and the area under it down to the base line. */
export function seriesPaths(
  values: number[],
  box: ChartBox,
  max: number,
): { line: string; area: string } {
  if (values.length === 0) return { line: '', area: '' }
  const { x, y } = scales(box, values.length, max)
  const points = values.map((v, i) => [x(i), y(v)] as [number, number])
  const line = smoothPath(points)
  const base = y(0).toFixed(1)
  const area = `${line} L${x(values.length - 1).toFixed(1)},${base} L${x(0).toFixed(1)},${base} Z`
  return { line, area }
}

/** Index of the day under a horizontal position inside the plot. */
export function dayAt(position: number, box: ChartBox, days: number): number {
  if (days <= 1) return 0
  const plotWidth = box.width - box.left - box.right
  const ratio = (position - box.left) / plotWidth
  return Math.min(days - 1, Math.max(0, Math.round(ratio * (days - 1))))
}

/** Days that get a date label: about one a week, always the first and the last. */
export function labelledDays(days: number, every = 5): number[] {
  if (days <= 0) return []
  const picked = new Set<number>([0, days - 1])
  for (let i = every; i < days - 2; i += every) picked.add(i)
  return [...picked].sort((a, b) => a - b)
}
