import { toApiError } from '../../lib/api/errors'
import { localDateTime } from '../../lib/datetime'
import type { AdminUser, PlanTier, SubscriptionTerm } from './api'

// Formatting and quick client-side checks for the CPanel. The API validates everything again.

const IST = 'Asia/Kolkata'

/** Today's date (yyyy-mm-dd) in India time – subscription dates are India dates (SRS FR-ADM-SUB-06). */
export function todayIso(): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: IST }).format(new Date())
}

export function formatDateTime(iso: string | null | undefined): string {
  return localDateTime(iso) ?? 'Not recorded'
}

export function formatDate(isoDate: string | null | undefined): string {
  if (!isoDate) return 'Not recorded'
  const date = new Date(`${isoDate.slice(0, 10)}T00:00:00Z`)
  if (Number.isNaN(date.getTime())) return 'Not recorded'
  return date.toLocaleDateString('en-IN', {
    timeZone: 'UTC',
    day: '2-digit',
    month: 'short',
    year: 'numeric',
  })
}

const inr = new Intl.NumberFormat('en-IN', {
  style: 'currency',
  currency: 'INR',
  maximumFractionDigits: 2,
})

export function formatMoney(value: number | null | undefined): string {
  return value === null || value === undefined ? 'Not set' : inr.format(value)
}

export function remainingLabel(days: number): string {
  return days < 0
    ? `Expired ${-days} days ago`
    : days === 0
      ? 'Ends today'
      : `${days} days remaining`
}

/** Trial length until the current one (Platform settings → General) is loaded. */
export const DEFAULT_TRIAL_DAYS = 15

/** End date for a term (same rule as the API). Custom terms keep the chosen end date. */
export function termEnd(
  start: string,
  term: SubscriptionTerm,
  trialDays: number = DEFAULT_TRIAL_DAYS,
): string {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(start) || term === 'Custom') return ''
  const date = new Date(`${start}T00:00:00Z`)
  if (term === 'Trial') {
    date.setUTCDate(date.getUTCDate() + trialDays)
  } else {
    const month = date.getUTCMonth()
    date.setUTCFullYear(date.getUTCFullYear() + (term === 'ThreeYears' ? 3 : 1))
    if (date.getUTCMonth() !== month) date.setUTCDate(0) // 29 Feb → 28 Feb
  }
  return date.toISOString().slice(0, 10)
}

/** Default allowances per plan (same as the API's PlanDefaults); adjustable per organisation. */
export const PLAN_DEFAULTS: Record<
  PlanTier,
  { orgAdmins: number; analysts: number; identifiers: number }
> = {
  Starter: { orgAdmins: 1, analysts: 4, identifiers: 10 },
  Professional: { orgAdmins: 1, analysts: 24, identifiers: 100 },
  Enterprise: { orgAdmins: 5, analysts: 95, identifiers: 1000 },
}

export const PLANS: PlanTier[] = ['Starter', 'Professional', 'Enterprise']

/** Status filter values of the organisation lists (Suspended, or the effective subscription status). */
export const DISPLAY_STATUSES = ['Active', 'Trial', 'Paused', 'Expired', 'Cancelled', 'Suspended']

/**
 * One quoted CSV cell. Values starting with = + - @ tab or CR are prefixed with ' so spreadsheet apps never run them
 * as formulas (CSV injection); quotes are doubled.
 */
export function csvCell(value: string): string {
  const safe = /^[=+\-@\t\r]/.test(value) ? `'${value}` : value
  return `"${safe.replaceAll('"', '""')}"`
}

export function initials(name: string): string {
  return name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]!.toUpperCase())
    .join('')
}

/** A safe, readable message for a failed API call (field errors joined, generic text for server errors). */
export function apiMessage(error: unknown): string {
  const apiError = toApiError(error)
  const fieldMessages = Object.values(apiError.fieldErrors).flat()
  if (fieldMessages.length > 0) return fieldMessages.slice(0, 5).join(' ')
  if (apiError.status === 0) return 'Cannot reach the server. Check that the API is running.'
  if (apiError.status >= 500) return 'Something went wrong on the server. Please try again.'
  return apiError.detail ?? apiError.title
}

// ── Identifier checks by catalogue rule (domain, public-ip, https-url[:host], email, keyword, bin) ─────

const DOMAIN = /^(?=.{1,253}$)(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}$/i

export function isDomain(value: string): boolean {
  return DOMAIN.test(value)
}

export function isEmail(value: string): boolean {
  const [local, domain, extra] = value.split('@')
  return (
    !!local &&
    !!domain &&
    extra === undefined &&
    local.length <= 64 &&
    !/\s/.test(value) &&
    isDomain(domain)
  )
}

function isIp(value: string): boolean {
  if (value.includes(':')) {
    try {
      return new URL(`http://[${value}]/`).hostname.length > 2
    } catch {
      return false
    }
  }
  const parts = value.split('.')
  return (
    parts.length === 4 &&
    parts.every((p) => /^\d{1,3}$/.test(p) && String(Number(p)) === p && Number(p) <= 255)
  )
}

function isHttpsUrl(value: string, host?: string): boolean {
  try {
    const url = new URL(value)
    return (
      url.protocol === 'https:' &&
      !url.username &&
      (!host || url.hostname === host || url.hostname.endsWith(`.${host}`))
    )
  } catch {
    return false
  }
}

/** Error text, or null when the value looks right. The API has the final say (e.g. private IP ranges). */
export function checkIdentifier(rule: string, raw: string): string | null {
  const value = raw.trim()
  if (!value) return 'Enter a value.'
  const [name, host] = rule.split(':', 2)
  switch (name) {
    case 'domain':
      return isDomain(value) ? null : 'Enter a domain such as example.com (no https:// or path).'
    case 'public-ip':
      return isIp(value) ? null : 'Enter a valid public IPv4 or IPv6 address.'
    case 'https-url':
      return isHttpsUrl(value, host)
        ? null
        : host
          ? `Enter an https:// link on ${host}.`
          : 'Enter a full https:// link.'
    case 'email':
      return isEmail(value) ? null : 'Enter a valid e-mail address.'
    case 'keyword':
      return value.length >= 2 && value.length <= 100 ? null : 'Keywords are 2–100 characters.'
    case 'bin':
      return /^(\d{6}|\d{8})$/.test(value) ? null : 'A BIN has 6 or 8 digits.'
    default:
      return null
  }
}

export function identifierPlaceholder(rule: string): string {
  const [name, host] = rule.split(':', 2)
  switch (name) {
    case 'domain':
      return 'example.com'
    case 'public-ip':
      return '203.0.113.10'
    case 'https-url':
      return host ? `https://${host}/…` : 'https://www.linkedin.com/company/example'
    case 'email':
      return 'person@example.com'
    case 'keyword':
      return 'Brand or monitoring keyword'
    case 'bin':
      return '6 or 8 digits'
    default:
      return ''
  }
}

const EMAIL_STATUS_LABELS: Record<NonNullable<AdminUser['invitationEmailStatus']>, string> = {
  Pending: 'e-mail queued',
  Sending: 'e-mail sending',
  Retrying: 'e-mail retrying',
  Sent: 'e-mail sent',
  Failed: 'e-mail failed – resend',
  Cancelled: 'e-mail cancelled',
}

/** "Invited <when> · 2× · e-mail sent" – the e-mail part only appears when e-mail delivery is on. */
export function invitationLine(u: AdminUser): string {
  const invited = u.invitationSentAt ? `Invited ${formatDateTime(u.invitationSentAt)}` : 'Invited'
  const parts = [invited, `${u.invitationCount}×`]
  if (u.invitationEmailStatus) {
    const label = EMAIL_STATUS_LABELS[u.invitationEmailStatus]
    parts.push(
      u.invitationEmailStatus === 'Failed' && u.invitationEmailError
        ? `${label} (${u.invitationEmailError})`
        : label,
    )
  }
  return parts.join(' · ')
}
