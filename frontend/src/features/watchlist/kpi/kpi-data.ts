/** One gauge card (asset page): value, ring, detail line and its trend over the chosen range. */
export interface Kpi {
  key: string
  label: string
  value: number
  /** Shown instead of the number (e.g. "92%"). */
  display?: string
  /** Ring fill, 0–100. */
  percent: number
  ringLabel: string
  detail: string
  series: number[]
  /** Theme colour of the ring and sparkline. */
  color: string
}

const n = (value: number) => value.toLocaleString('en-IN')

/** "+3 in 30 days", "−1 in 7 days" or "No change in 30 days" for a running series. */
export function deltaText(
  series: number[],
  days: number,
): { text: string; direction: 'up' | 'down' | 'flat' } {
  const first = series[0] ?? 0
  const last = series.at(-1) ?? 0
  const change = last - first
  if (series.length < 2 || change === 0)
    return { text: `No change in ${days} days`, direction: 'flat' }
  return change > 0
    ? { text: `+${n(change)} in ${days} days`, direction: 'up' }
    : { text: `−${n(-change)} in ${days} days`, direction: 'down' }
}
