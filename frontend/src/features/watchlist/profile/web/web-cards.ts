/** The six cards of the Web Security tab, worked out from the API data (pure, unit-tested). */
import { formatDay } from '../../format'
import type { WebSecurity } from '../api'

export type Tone = 'good' | 'warn' | 'bad' | 'muted'

export const TONE_COLOR: Record<Tone, string> = {
  good: 'var(--emerald)',
  warn: 'var(--amber)',
  bad: 'var(--critical)',
  muted: 'var(--muted-foreground)',
}

export type CardIcon = 'lock' | 'shield' | 'list' | 'globe' | 'monitor' | 'admin'

export interface WebFact {
  label: string
  value: string
  tone?: Tone
}

export interface WebCard {
  key: string
  title: string
  icon: CardIcon
  /** The big status line ("Valid", "Detected", "Grade B"…). */
  status: string
  tone: Tone
  /** 0–100 for a bar under the status (certificate life left, header grade); none when not meaningful. */
  meter?: number
  facts: WebFact[]
}

const NOT_CHECKED = 'Not checked'

/** "200 OK", "301 Moved Permanently"… for the common codes, the number otherwise. */
export function statusText(code: number | null): string {
  if (code === null) return '—'
  const names: Record<number, string> = {
    200: 'OK',
    301: 'Moved Permanently',
    302: 'Found',
    403: 'Forbidden',
    404: 'Not Found',
    500: 'Server Error',
    502: 'Bad Gateway',
    503: 'Unavailable',
  }
  return names[code] ? `${code} ${names[code]}` : String(code)
}

/** How good a header grade is, for its bar (A+ full, F almost empty). */
export function gradeMeter(grade: string | null): number | undefined {
  const meter: Record<string, number> = { 'A+': 100, A: 90, B: 75, C: 60, D: 45, E: 30, F: 15 }
  return grade ? meter[grade.toUpperCase()] : undefined
}

const yesNo = (value: boolean | null, yes: string, no: string): string =>
  value === null ? '—' : value ? yes : no

function certificate(web: WebSecurity): WebCard {
  const c = web.certificate
  const tone: Tone =
    c.state === 'Valid'
      ? 'good'
      : c.state === 'Expiring'
        ? 'warn'
        : c.state === NOT_CHECKED
          ? 'muted'
          : 'bad'
  return {
    key: 'certificate',
    title: 'SSL/TLS Certificate',
    icon: 'lock',
    status: c.state,
    tone,
    meter:
      c.daysRemaining === null
        ? undefined
        : Math.max(0, Math.min(100, (c.daysRemaining / 90) * 100)),
    facts: [
      { label: 'Issuer', value: c.issuer ?? '—' },
      { label: 'Expiry date', value: c.expiresAt ? formatDay(c.expiresAt) : '—' },
      {
        label: 'Days remaining',
        value: c.daysRemaining === null ? '—' : `${c.daysRemaining.toLocaleString('en-IN')} days`,
        tone:
          c.daysRemaining === null
            ? undefined
            : c.daysRemaining < 0
              ? 'bad'
              : c.daysRemaining <= 30
                ? 'warn'
                : 'good',
      },
      ...(c.protection ? [{ label: 'Protection', value: c.protection }] : []),
    ],
  }
}

function firewall(web: WebSecurity): WebCard {
  const f = web.firewall
  const tone: Tone =
    f.state === 'Detected'
      ? f.blocking === 'Not blocking'
        ? 'warn'
        : 'good'
      : f.state === NOT_CHECKED
        ? 'muted'
        : 'bad'
  return {
    key: 'firewall',
    title: 'Web Application Firewall',
    icon: 'shield',
    status: f.state,
    tone,
    facts: [
      { label: 'Provider', value: f.vendor ?? '—' },
      {
        label: 'Attack test',
        value: f.blocking ?? '—',
        tone:
          f.blocking === 'Blocking' ? 'good' : f.blocking === 'Not blocking' ? 'bad' : undefined,
      },
    ],
  }
}

function headers(web: WebSecurity): WebCard {
  const h = web.headers
  const issues = h.missing.length + h.weak.length
  const tone: Tone = !h.checked
    ? 'muted'
    : h.missing.length > 0
      ? 'bad'
      : h.weak.length > 0
        ? 'warn'
        : 'good'
  return {
    key: 'headers',
    title: 'Security Headers',
    icon: 'list',
    status: !h.checked
      ? NOT_CHECKED
      : h.grade
        ? `Grade ${h.grade}`
        : issues === 0
          ? 'All set'
          : `${issues} issues`,
    tone,
    meter: h.checked ? gradeMeter(h.grade) : undefined,
    facts: [
      {
        label: 'Missing',
        value: h.checked ? `${h.missing.length} headers` : '—',
        tone: h.missing.length > 0 ? 'bad' : h.checked ? 'good' : undefined,
      },
      {
        label: 'Weak',
        value: h.checked ? `${h.weak.length} headers` : '—',
        tone: h.weak.length > 0 ? 'warn' : h.checked ? 'good' : undefined,
      },
      ...(h.missing.length > 0
        ? [{ label: 'Add first', value: h.missing.slice(0, 2).join(', ') }]
        : []),
    ],
  }
}

function https(web: WebSecurity): WebCard {
  const s = web.https
  return {
    key: 'https',
    title: 'HTTPS Security',
    icon: 'globe',
    status: s.state,
    tone:
      s.state === 'Enabled'
        ? s.redirect === false
          ? 'warn'
          : 'good'
        : s.state === NOT_CHECKED
          ? 'muted'
          : 'bad',
    facts: [
      {
        label: 'HTTPS',
        value:
          s.state === NOT_CHECKED ? '—' : s.httpsStatus === null ? 'Not available' : 'Available',
        tone: s.httpsStatus === null ? undefined : 'good',
      },
      {
        label: 'HTTP to HTTPS redirect',
        value: yesNo(s.redirect, 'Enabled', 'Not enabled'),
        tone: s.redirect === null ? undefined : s.redirect ? 'good' : 'warn',
      },
    ],
  }
}

function availability(web: WebSecurity): WebCard {
  const a = web.availability
  return {
    key: 'availability',
    title: 'Website Availability',
    icon: 'monitor',
    status: a.state,
    tone: a.state === 'Reachable' ? 'good' : a.state === NOT_CHECKED ? 'muted' : 'bad',
    facts: [
      { label: 'HTTPS status', value: statusText(a.httpsStatus) },
      { label: 'HTTP status', value: statusText(a.httpStatus) },
      { label: 'Last checked', value: a.checkedAt ? formatDay(a.checkedAt) : '—' },
    ],
  }
}

function admin(web: WebSecurity): WebCard {
  const a = web.admin
  return {
    key: 'admin',
    title: 'Exposed Admin',
    icon: 'admin',
    status: a.total === 0 ? 'None found' : `${a.total.toLocaleString('en-IN')} Detected`,
    tone: a.total === 0 ? 'good' : a.open > 0 ? 'bad' : 'warn',
    facts: [
      { label: 'Admin pages', value: a.total.toLocaleString('en-IN') },
      {
        label: 'Open without login',
        value: a.open.toLocaleString('en-IN'),
        tone: a.open > 0 ? 'bad' : 'good',
      },
      ...(a.portals.length > 0 ? [{ label: 'Found', value: a.portals.join(', ') }] : []),
    ],
  }
}

export function webCards(web: WebSecurity): WebCard[] {
  return [certificate(web), firewall(web), headers(web), https(web), availability(web), admin(web)]
}
