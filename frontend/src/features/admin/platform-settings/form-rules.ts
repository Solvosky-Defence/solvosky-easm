import type { CatalogStatus } from '../../catalog/api'
import type { GeneralSettings, ModuleSettings, ScanningSettings } from './example-data'

// Limits and small rules of the Platform settings forms. The API has to enforce the same limits when it is built.

export interface Limit {
  min: number
  max: number
}

type NumberKeys<T> = { [K in keyof T]: T[K] extends number ? K : never }[keyof T]

export const GENERAL_LIMITS: Record<NumberKeys<GeneralSettings>, Limit> = {
  trialDays: { min: 1, max: 90 },
  invitationExpiryHours: { min: 1, max: 72 },
}

export const SCANNING_LIMITS: Record<NumberKeys<ScanningSettings>, Limit> = {
  dailyManualLimit: { min: 1, max: 100 },
  autoIntervalHours: { min: 6, max: 168 },
  parallelScans: { min: 1, max: 8 },
  dnsPerSecond: { min: 1, max: 200 },
  httpPerSecond: { min: 1, max: 50 },
}

export const PLAN_LIMITS: Record<'orgAdmins' | 'analysts' | 'identifiers', Limit> = {
  orgAdmins: { min: 1, max: 100_000 },
  analysts: { min: 0, max: 100_000 },
  identifiers: { min: 1, max: 100_000 },
}

/** Error text for a typed number, or null when it can be saved. */
export function limitError(text: string, { min, max }: Limit): string | null {
  const value = Number(text)
  return /^\d+$/.test(text.trim()) && value >= min && value <= max
    ? null
    : `Enter a whole number from ${min} to ${max.toLocaleString('en-IN')}.`
}

/** A copy of the list with one item moved by one place; the same list when it cannot move. */
export function moveItem<T>(items: T[], index: number, by: -1 | 1): T[] {
  const target = index + by
  if (index < 0 || index >= items.length || target < 0 || target >= items.length) return items
  const next = [...items]
  ;[next[index], next[target]] = [next[target]!, next[index]!]
  return next
}

export const STATUS_LABELS: Record<CatalogStatus, string> = {
  Active: 'Active',
  Beta: 'Beta',
  ComingSoon: 'Coming soon',
  Hidden: 'Hidden',
}

/** Without a scanner a page cannot go live; its current status always stays selectable. */
export function allowedStatuses(hasScanner: boolean, current: CatalogStatus): CatalogStatus[] {
  const all: CatalogStatus[] = ['Active', 'Beta', 'ComingSoon', 'Hidden']
  return all.filter((s) => hasScanner || s === current || s === 'ComingSoon' || s === 'Hidden')
}

/** "Chrome on Windows" from a user agent; only a hint for recognising a device. */
export function deviceLabel(userAgent: string | undefined): string {
  if (!userAgent) return 'Unknown device'
  const find = (list: [RegExp, string][]) => list.find(([pattern]) => pattern.test(userAgent))?.[1]
  // Order matters: Edge and Opera also say "Chrome", Chrome also says "Safari", Android also says "Linux".
  const browser = find([
    [/Edg/, 'Edge'],
    [/OPR/, 'Opera'],
    [/Firefox|FxiOS/, 'Firefox'],
    [/Chrome|CriOS/, 'Chrome'],
    [/Safari/, 'Safari'],
  ])
  const system = find([
    [/Windows/, 'Windows'],
    [/Android/, 'Android'],
    [/iPhone|iPad/, 'iOS'],
    [/Mac OS/, 'macOS'],
    [/Linux/, 'Linux'],
  ])
  if (!browser && !system) return 'Unknown device'
  return browser && system ? `${browser} on ${system}` : (browser ?? system ?? 'Unknown device')
}

/** True when the edited module differs from the saved one (names, status or page order). */
export function moduleChanged(saved: ModuleSettings, draft: ModuleSettings): boolean {
  const key = (m: ModuleSettings) =>
    JSON.stringify([
      m.name.trim(),
      m.status,
      m.subModules.map((s) => [s.code, s.name.trim(), s.status]),
    ])
  return key(saved) !== key(draft)
}
