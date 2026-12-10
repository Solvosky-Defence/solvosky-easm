// The API always sends UTC (ISO 8601 with Z). The UI shows IST by default (SRS FR-TIME-01/02); a Super Admin can
// choose another time zone in Platform settings → General. It arrives with GET /me, before any page shows a time.

export const DEFAULT_TIME_ZONE = 'Asia/Kolkata'

const options = { dateStyle: 'medium', timeStyle: 'short' } as const

const utcFormatter = new Intl.DateTimeFormat('en-GB', { timeZone: 'UTC', ...options })

let timeZone = DEFAULT_TIME_ZONE
let formatter = new Intl.DateTimeFormat('en-IN', { timeZone, ...options })

/** Sets the zone every time is shown in. An unknown zone (or none) keeps the default. */
export function setDisplayTimeZone(zone: string | null | undefined): void {
  const next = zone || DEFAULT_TIME_ZONE
  if (next === timeZone) return
  try {
    formatter = new Intl.DateTimeFormat('en-IN', { timeZone: next, ...options })
    timeZone = next
  } catch {
    formatter = new Intl.DateTimeFormat('en-IN', { timeZone: DEFAULT_TIME_ZONE, ...options })
    timeZone = DEFAULT_TIME_ZONE
  }
}

/** Short name of the display zone: "IST", "UTC", "GMT+4". */
export function timeZoneLabel(at: Date = new Date()): string {
  if (timeZone === DEFAULT_TIME_ZONE) return 'IST'
  if (timeZone === 'UTC') return 'UTC'
  // An offset rather than a name: names like "GST" are ambiguous and differ between browsers.
  const part = new Intl.DateTimeFormat('en-GB', { timeZone, timeZoneName: 'shortOffset' })
    .formatToParts(at)
    .find((p) => p.type === 'timeZoneName')
  return part?.value ?? timeZone
}

function toDate(value: string | Date | null | undefined): Date | null {
  if (!value) {
    return null
  }

  const date = typeof value === 'string' ? new Date(value) : value
  return Number.isNaN(date.getTime()) ? null : date
}

/** Date and time without the zone name, or null for empty or invalid values. */
export function localDateTime(value: string | Date | null | undefined): string | null {
  const date = toDate(value)
  return date ? formatter.format(date) : null
}

/** e.g. "28 Nov 2026, 6:53 pm IST"; "—" for empty or invalid values. */
export function formatLocal(value: string | Date | null | undefined): string {
  const date = toDate(value)
  return date ? `${formatter.format(date)} ${timeZoneLabel(date)}` : '—'
}

/** e.g. "28 Nov 2026, 13:23 UTC" – shown as secondary text where the design needs it (Audit Log). */
export function formatUtc(value: string | Date | null | undefined): string {
  const date = toDate(value)
  return date ? `${utcFormatter.format(date)} UTC` : '—'
}
