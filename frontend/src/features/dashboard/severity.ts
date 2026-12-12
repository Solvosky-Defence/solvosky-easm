import type { SeverityCounts } from './overview-api'

export type SeverityKey = 'critical' | 'high' | 'medium' | 'low'

/** The four severities, most serious first, with their theme colour. */
export const SEVERITIES: { key: SeverityKey; label: string; color: string; text: string }[] = [
  { key: 'critical', label: 'Critical', color: 'var(--sev-critical)', text: 'text-critical' },
  { key: 'high', label: 'High', color: 'var(--sev-high)', text: 'text-high' },
  { key: 'medium', label: 'Medium', color: 'var(--sev-medium)', text: 'text-medium' },
  { key: 'low', label: 'Low', color: 'var(--sev-low)', text: 'text-low' },
]

/** Share of each severity in percent (0 when there is nothing open). */
export function shares(counts: SeverityCounts): Record<SeverityKey, number> {
  const total = counts.critical + counts.high + counts.medium + counts.low
  const share = (n: number) => (total > 0 ? (n / total) * 100 : 0)
  return {
    critical: share(counts.critical),
    high: share(counts.high),
    medium: share(counts.medium),
    low: share(counts.low),
  }
}

/** Colour of a rating: green for A/B, yellow C, orange D, red F. */
export function gradeColor(grade: string): string {
  switch (grade) {
    case 'A':
    case 'B':
      return 'var(--emerald)'
    case 'C':
      return 'var(--sev-medium)'
    case 'D':
      return 'var(--sev-high)'
    default:
      return 'var(--sev-critical)'
  }
}

/** "just now", "12 min ago", "3 h ago", "2 days ago"; older dates as a date. */
export function timeAgo(iso: string | null | undefined, now: Date = new Date()): string {
  if (!iso) return 'never'
  const at = new Date(iso)
  if (Number.isNaN(at.getTime())) return 'never'
  const minutes = Math.floor((now.getTime() - at.getTime()) / 60_000)
  if (minutes < 1) return 'just now'
  if (minutes < 60) return `${minutes} min ago`
  const hours = Math.floor(minutes / 60)
  if (hours < 24) return `${hours} h ago`
  const days = Math.floor(hours / 24)
  if (days < 30) return `${days} day${days === 1 ? '' : 's'} ago`
  return at.toLocaleDateString('en-IN', { day: 'numeric', month: 'short', year: 'numeric' })
}
