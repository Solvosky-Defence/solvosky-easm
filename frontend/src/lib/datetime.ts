// The API always sends UTC (ISO 8601 with Z). The UI shows IST by default (SRS FR-TIME-01/02).

const istFormatter = new Intl.DateTimeFormat('en-IN', {
  timeZone: 'Asia/Kolkata',
  dateStyle: 'medium',
  timeStyle: 'short',
})

const utcFormatter = new Intl.DateTimeFormat('en-GB', {
  timeZone: 'UTC',
  dateStyle: 'medium',
  timeStyle: 'short',
})

function toDate(value: string | Date | null | undefined): Date | null {
  if (!value) {
    return null
  }

  const date = typeof value === 'string' ? new Date(value) : value
  return Number.isNaN(date.getTime()) ? null : date
}

/** e.g. "28 Nov 2026, 6:53 pm IST"; "—" for empty or invalid values. */
export function formatIst(value: string | Date | null | undefined): string {
  const date = toDate(value)
  return date ? `${istFormatter.format(date)} IST` : '—'
}

/** e.g. "28 Nov 2026, 13:23 UTC" – shown as secondary text where the design needs it (Audit Log). */
export function formatUtc(value: string | Date | null | undefined): string {
  const date = toDate(value)
  return date ? `${utcFormatter.format(date)} UTC` : '—'
}
