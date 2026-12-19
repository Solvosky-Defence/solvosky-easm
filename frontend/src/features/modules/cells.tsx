import {
  Check,
  CircleHelp,
  ExternalLink,
  Eye,
  EyeOff,
  Globe,
  Lock,
  LockOpen,
  Mail,
  MessageSquare,
  ShieldAlert,
  ShieldCheck,
  ShieldHalf,
  ShieldOff,
  ShieldQuestion,
  X,
  Image as ImageIcon,
} from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import { useState } from 'react'
import { Badge, severityTone } from '../../components/ui/Badge'
import { cn } from '../../lib/cn'
import { LiveStateIcon } from './LiveStateIcon'
import { CountryFlag } from './CountryFlag'
import { asText, hostLink, portalLink } from './text'
import { FINDING_STATUSES } from './types'
import type { CellKind, FindingStatus, ResultRow } from './types'

// One renderer per cell kind, so the same data always looks the same in every module (SRS FR-UI-06).
// Values are rendered as React text – never as HTML.

/** Long text longer than this gets a "View" button that shows the full text. */
export const LONG_TEXT_LIMIT = 80

const statusStyles: Record<FindingStatus, string> = {
  Open: 'border-critical/40 bg-critical/12 text-critical',
  Fixed: 'border-emerald/40 bg-emerald/12 text-emerald',
  'Accept Risk': 'border-amber/40 bg-amber/12 text-amber',
  'False Positive': 'border-info/40 bg-info/12 text-info',
}

export function StatusSelect({
  value,
  onChange,
  label,
  disabled,
}: {
  value: FindingStatus
  onChange: (status: FindingStatus) => void
  label: string
  disabled?: boolean
}) {
  return (
    <select
      aria-label={label}
      value={value}
      disabled={disabled}
      onChange={(event) => onChange(event.target.value as FindingStatus)}
      className={cn(
        'h-8 min-w-28 cursor-pointer rounded-lg border px-2 text-[12px] font-semibold shadow-xs transition duration-150 hover:shadow-md focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40 disabled:cursor-not-allowed disabled:shadow-none',
        statusStyles[value],
      )}
    >
      {FINDING_STATUSES.map((status) => (
        <option key={status} value={status} className="bg-popover text-popover-foreground">
          {status}
        </option>
      ))}
    </select>
  )
}

function gradeClass(grade: string): string {
  if (grade.startsWith('A')) return 'border-emerald/40 bg-emerald/12 text-emerald'
  if (grade.startsWith('B')) return 'border-low/40 bg-low/12 text-low'
  if (grade.startsWith('C')) return 'border-amber/40 bg-amber/12 text-amber'
  return 'border-critical/40 bg-critical/12 text-critical'
}

function daysClass(days: number): string {
  if (days < 0) return 'text-critical'
  if (days < 30) return 'text-high'
  if (days < 90) return 'text-amber'
  return 'text-emerald'
}

const TONES = new Set(['good', 'warn', 'bad', 'neutral'])

/** Text colour of a scanner tone (good / warn / bad / neutral), as used by the SSL lock. */
export function toneTextClass(tone: string): string {
  return tone === 'good'
    ? 'text-emerald'
    : tone === 'warn'
      ? 'text-amber'
      : tone === 'neutral'
        ? 'text-muted-foreground'
        : 'text-critical'
}

/** What a cell can ask the page to do. Every handler is optional so cells also work in the drawer. */
export interface CellActions {
  onStatusChange: (status: FindingStatus) => void
  /** Opens the details drawer (Alert ID click). */
  onOpen?: () => void
  onViewText?: (title: string, text: string) => void
  /**
   * Opens or closes the row's details under it (tables whose rows expand). When set, "View" on a long text opens the
   * row – the full text and its evidence show there – instead of a popup.
   */
  onExpand?: () => void
  /** The row's details are open (the "View" button then reads "Hide"). */
  expanded?: boolean
  onReveal?: (field: string) => void
  onComments?: () => void
  onTakedown?: () => void
}

export function Cell({
  kind,
  field,
  header,
  value,
  subText,
  row,
  readOnly,
  takedown,
  commentCount = 0,
  actions,
}: {
  kind: CellKind
  field: string
  header: string
  value: unknown
  subText?: string
  row: ResultRow
  readOnly: boolean
  /** Show the Takedown button in the actions cell. */
  takedown?: boolean
  commentCount?: number
  actions: CellActions
}) {
  const text = asText(value)
  const main = renderMain()

  // Optional second line (description, full URL) under text-like values.
  if (
    subText &&
    ['text', 'strongText', 'domain', 'mono', 'monoStrong', 'muted', 'lookalike'].includes(kind)
  ) {
    return (
      <span className="flex min-w-0 flex-col">
        {main}
        <span
          className="mt-0.5 max-w-[22rem] truncate text-[10.5px] text-muted-foreground"
          title={subText}
        >
          {subText}
        </span>
      </span>
    )
  }
  return main

  function renderMain() {
    switch (kind) {
      case 'id':
        return actions.onOpen ? (
          <button
            type="button"
            onClick={actions.onOpen}
            className="whitespace-nowrap rounded font-mono text-[12px] font-semibold text-cyan underline-offset-4 transition-colors hover:text-primary hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40"
            aria-label={`Open details of ${text}`}
          >
            {text}
          </button>
        ) : (
          <span className="whitespace-nowrap font-mono text-[11px] font-semibold text-cyan">
            {text}
          </span>
        )
      case 'mono':
        // Long URLs (BIMI logo / certificate …) wrap onto up to 3 lines in a narrow column; full value on hover.
        return /^https?:\/\//i.test(text) ? (
          <span
            className="line-clamp-3 block w-[15rem] max-w-[15rem] break-all font-mono text-[10.5px] leading-snug"
            title={text}
          >
            {text}
          </span>
        ) : (
          <span className="font-mono text-[11px]">{text}</span>
        )
      case 'monoStrong':
        return <span className="font-mono text-[11px] font-bold">{text}</span>
      case 'domain': {
        // Host names: bold, theme colour (black on light, white on dark) in the normal UI font.
        const href = hostLink(text)
        return href ? (
          <a
            href={href}
            target="_blank"
            rel="noopener noreferrer nofollow"
            title={`Open ${href} in a new tab`}
            aria-label={`${text} (opens in a new tab)`}
            className="group inline-flex items-center gap-1 font-sans text-[13px] font-bold tracking-tight text-foreground underline-offset-2 hover:underline"
          >
            {text}
            <ExternalLink
              className="size-3 shrink-0 opacity-0 transition-opacity group-hover:opacity-70 group-focus-visible:opacity-70"
              aria-hidden="true"
            />
          </a>
        ) : (
          <span className="font-sans text-[13px] font-bold tracking-tight text-foreground">
            {text}
          </span>
        )
      }
      case 'muted':
        return <span className="text-muted-foreground">{text}</span>
      case 'longText': {
        const inline = !!actions.onExpand
        const long = text.length > LONG_TEXT_LIMIT && (inline || !!actions.onViewText)
        return (
          <span className="flex max-w-[24rem] items-start gap-2">
            <span
              className={cn(
                'text-muted-foreground',
                !(inline && actions.expanded) && 'line-clamp-2',
              )}
            >
              {text}
            </span>
            {long && (
              <button
                type="button"
                onClick={() => (inline ? actions.onExpand?.() : actions.onViewText?.(header, text))}
                className="shrink-0 rounded-md border border-border px-1.5 py-0.5 text-[10px] font-semibold text-primary hover:border-primary/50"
                aria-expanded={inline ? !!actions.expanded : undefined}
                aria-label={`${inline && actions.expanded ? 'Hide' : 'View'} full ${header.toLowerCase()} of ${row.id}`}
              >
                {inline && actions.expanded ? 'Hide' : 'View'}
              </button>
            )}
          </span>
        )
      }
      case 'date':
        return (
          <span className="whitespace-nowrap font-mono text-[11px] text-muted-foreground">
            {text}
          </span>
        )
      case 'severity':
        return (
          <Badge tone={severityTone(row.severity)} dot>
            {row.severity}
          </Badge>
        )
      case 'status':
        return (
          <StatusSelect
            value={row.status}
            onChange={actions.onStatusChange}
            label={`Status of ${row.id}`}
            disabled={readOnly}
          />
        )
      case 'score': {
        // No score is not a score of 0 (which would read as the worst result).
        if (value === null || value === undefined || value === '') return <span>—</span>
        const score = Math.max(0, Math.min(100, Number(value) || 0))
        const color =
          score >= 70 ? 'var(--emerald)' : score >= 40 ? 'var(--amber)' : 'var(--critical)'
        return (
          <span className="flex min-w-28 items-center gap-2">
            <span className="h-1.5 flex-1 overflow-hidden rounded-full bg-surface-2">
              <span
                className="block h-full rounded-full"
                style={{ width: `${score}%`, background: color }}
              />
            </span>
            <span className="font-mono text-[11px] tabular-nums">{score}/100</span>
          </span>
        )
      }
      case 'tags': {
        const tags = Array.isArray(value) ? value : text === '—' ? [] : [text]
        const shown = tags.slice(0, 6)
        return (
          <span className="flex max-w-[24rem] flex-wrap gap-1">
            {shown.map((tag) => (
              <span
                key={tag}
                className="rounded border border-border bg-surface-2 px-1.5 py-0.5 text-[10px] text-muted-foreground"
              >
                {tag}
              </span>
            ))}
            {tags.length > shown.length && (
              <span className="rounded border border-primary/30 px-1.5 py-0.5 text-[10px] font-semibold text-primary">
                +{tags.length - shown.length} more
              </span>
            )}
          </span>
        )
      }
      case 'techTags': {
        // Two technologies and "+N"; the row details list every one.
        const tags = Array.isArray(value)
          ? value.filter((t): t is string => typeof t === 'string')
          : text === '—'
            ? []
            : [text]
        const shown = tags.slice(0, 2)
        return (
          <span className="flex max-w-[18rem] flex-wrap items-center gap-1" title={tags.join(', ')}>
            {shown.map((tag) => (
              <span
                key={tag}
                className="whitespace-nowrap rounded border border-border bg-surface-2 px-1.5 py-0.5 text-[10px] text-muted-foreground"
              >
                {tag}
              </span>
            ))}
            {tags.length > shown.length && (
              <span className="rounded border border-primary/30 px-1.5 py-0.5 text-[10px] font-semibold text-primary">
                +{tags.length - shown.length}
              </span>
            )}
            {tags.length === 0 && <span className="text-muted-foreground">—</span>}
          </span>
        )
      }
      case 'lifecycle': {
        // Lifecycle of the host's technologies: "2 EOL" red, "3 Outdated" / "1 EOL approaching" orange,
        // "All supported" green, "Not verifiable" grey.
        const badges = Array.isArray(value)
          ? value.filter((b): b is string => typeof b === 'string')
          : text === '—'
            ? []
            : [text]
        if (badges.length === 0) return <span className="text-muted-foreground">—</span>
        const tone = (b: string) =>
          / EOL$/.test(b)
            ? 'border-critical/30 bg-critical/12 text-critical'
            : / (Outdated|EOL approaching)$/.test(b)
              ? 'border-amber/30 bg-amber/12 text-amber'
              : b === 'All supported'
                ? 'border-emerald/30 bg-emerald/12 text-emerald'
                : 'border-border bg-muted text-muted-foreground'
        return (
          <span className="flex flex-wrap items-center gap-1">
            {badges.map((b) => (
              <span
                key={b}
                className={cn(
                  'whitespace-nowrap rounded-full border px-2 py-0.5 text-[11px] font-semibold',
                  tone(b),
                )}
              >
                {b}
              </span>
            ))}
          </span>
        )
      }
      case 'portProtocol': {
        // Port number in bold with its protocol: "3306 / TCP".
        const protocol =
          typeof row.protocol === 'string' && row.protocol && row.protocol !== '—'
            ? row.protocol.toUpperCase()
            : null
        return (
          <span className="whitespace-nowrap">
            <span className="font-mono text-[13px] font-bold tabular-nums text-foreground">
              {text}
            </span>
            {protocol && <span className="text-muted-foreground"> / {protocol}</span>}
          </span>
        )
      }
      case 'bimiLogo': {
        const href = /^https:\/\/[^\s]+$/i.test(text) ? text : null
        const image =
          typeof row.logoImage === 'string' &&
          row.logoImage.startsWith('data:image/svg+xml;base64,')
            ? row.logoImage
            : null
        if (!href && !image) return <span className="text-muted-foreground">—</span>
        return <BimiLogo href={href} image={image} domain={String(row.domain ?? '')} />
      }
      case 'bimiCert': {
        const href = /^https:\/\/[^\s]+$/i.test(text) ? text : null
        if (!href) return <span className="text-muted-foreground">—</span>
        const tone = typeof row.certificateTone === 'string' ? row.certificateTone : 'neutral'
        const kind =
          row.certificateKind === 'VMC' || row.certificateKind === 'CMC'
            ? row.certificateKind
            : null
        return <CertificateMedal href={href} problem={tone === 'bad'} kind={kind} />
      }
      case 'portalPath': {
        // Admin address in blue (opens the real login page) and the portal's name as a violet chip.
        const href = portalLink(row)
        const portal = typeof row.portal === 'string' && row.portal ? row.portal : null
        return (
          <span className="flex flex-wrap items-center gap-2">
            {href ? (
              <a
                href={href}
                target="_blank"
                rel="noopener noreferrer nofollow"
                title={`Open ${href} in a new tab`}
                aria-label={`${text} – open the login page in a new tab`}
                className="group inline-flex items-center gap-1 whitespace-nowrap font-mono text-[12px] font-semibold text-info underline-offset-4 hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40"
              >
                {text}
                <ExternalLink
                  className="size-3 shrink-0 opacity-0 transition-opacity group-hover:opacity-80 group-focus-visible:opacity-80"
                  aria-hidden="true"
                />
              </a>
            ) : (
              <span className="whitespace-nowrap font-mono text-[12px] font-semibold text-info">
                {text}
              </span>
            )}
            {portal && (
              <span className="whitespace-nowrap rounded-md border border-violet/35 bg-violet/12 px-2 py-0.5 text-[11px] font-medium text-violet">
                {portal}
              </span>
            )}
          </span>
        )
      }
      case 'hostList': {
        const hosts = (
          Array.isArray(value) ? value : text === '—' || text === '' ? [] : [text]
        ).map(String)
        if (hosts.length === 0) return <span className="italic text-muted-foreground">Unknown</span>
        // Two domains and "+N" so the row stays short; all of them in the tooltip and the row details.
        const shown = hosts.slice(0, 2)
        return (
          <span
            className="flex max-w-[22rem] flex-wrap items-center gap-1"
            title={hosts.join('\n')}
          >
            {shown.map((host) => (
              <span
                key={host}
                className="max-w-[13rem] truncate rounded border border-border bg-surface-2 px-1.5 py-0.5 font-mono text-[10.5px] text-muted-foreground"
              >
                {host}
              </span>
            ))}
            {hosts.length > shown.length && (
              <span className="rounded border border-primary/30 px-1.5 py-0.5 text-[10px] font-semibold text-primary">
                +{hosts.length - shown.length}
              </span>
            )}
          </span>
        )
      }
      case 'masked':
        return (
          <span className="inline-flex items-center gap-1.5 font-mono text-[11px]">
            <span>{text}</span>
            {actions.onReveal ? (
              <button
                type="button"
                onClick={() => actions.onReveal?.(field)}
                className="inline-flex items-center gap-1 rounded-md border border-border px-1.5 py-0.5 font-sans text-[10px] font-semibold text-muted-foreground hover:border-primary/50 hover:text-primary"
                aria-label={`Click to reveal ${header.toLowerCase()} of ${row.id}`}
              >
                <Eye className="size-3" aria-hidden="true" />
                Reveal
              </button>
            ) : (
              <span className="sr-only">Masked value</span>
            )}
          </span>
        )
      case 'grade':
        return (
          <span
            className={cn(
              'inline-grid h-6 min-w-6 place-items-center rounded-md border px-1 font-mono text-[11px] font-bold',
              gradeClass(text),
            )}
          >
            {text}
          </span>
        )
      case 'expiry': {
        // Expiry date, with the days left (or since expiry) on a second line in the band colour.
        const raw = row.remainingDays
        const days = raw === '' || raw == null ? Number.NaN : Number(raw)
        return (
          <span className="flex flex-col leading-tight">
            <span className="whitespace-nowrap font-mono text-[11px] font-semibold">{text}</span>
            {!Number.isNaN(days) && (
              <span
                className={cn(
                  'mt-0.5 whitespace-nowrap text-[10px] font-semibold',
                  daysClass(days),
                )}
              >
                {days < 0
                  ? `Expired ${Math.abs(days)} day${Math.abs(days) === 1 ? '' : 's'} ago`
                  : days === 0
                    ? 'Expires today'
                    : `${days} day${days === 1 ? '' : 's'} left`}
              </span>
            )}
          </span>
        )
      }
      case 'days': {
        const days = Number(value)
        // CertPulse: the same colour as the row's SSL lock, so the countdown and the lock always agree.
        const lockTone =
          typeof row.sslTone === 'string' && TONES.has(row.sslTone) ? row.sslTone : ''
        return (
          <span
            className={cn(
              'font-mono text-[11px] font-semibold tabular-nums',
              lockTone ? toneTextClass(lockTone) : daysClass(days),
            )}
          >
            {Number.isNaN(days)
              ? text
              : days < 0
                ? `Expired ${Math.abs(days)}d ago`
                : `${days} days`}
          </span>
        )
      }
      case 'blacklist': {
        const hits = Number(value) || 0
        return hits === 0 ? (
          <span className="inline-flex items-center gap-1 text-emerald">
            <Check className="size-3.5" aria-hidden="true" /> Clean
          </span>
        ) : (
          <span className="inline-flex items-center gap-1 text-critical">
            <X className="size-3.5" aria-hidden="true" /> {hits} detected
          </span>
        )
      }
      case 'ssl': {
        // With a tone (CertPulse): the lock icon only, coloured like the template; the state is the tooltip.
        const sslTone = asText(row[`${field}Tone`])
        if (sslTone) {
          const LockIcon = sslTone === 'bad' ? LockOpen : Lock
          return (
            <span
              className={cn('inline-flex items-center justify-center', toneTextClass(sslTone))}
              title={text}
            >
              <LockIcon className="size-4" aria-hidden="true" />
              <span className="sr-only">{text}</span>
            </span>
          )
        }
        const secure = text === 'Secure'
        return (
          <span
            className={cn(
              'inline-flex items-center gap-1',
              secure ? 'text-emerald' : 'text-critical',
            )}
          >
            <Lock className="size-3.5" aria-hidden="true" />
            {text}
          </span>
        )
      }
      case 'liveState':
        return <LiveStateIcon state={text} />
      case 'privacy':
        return <PrivacyIcon value={text} />
      case 'ipList': {
        // Several addresses: one per line, so the column stays narrow.
        const ips = text
          .split(',')
          .map((ip) => ip.trim())
          .filter((ip) => ip && ip !== '—')
        if (ips.length === 0) return <span>—</span>
        return (
          <span className="flex flex-col items-start gap-0.5 font-mono text-[11px] tabular-nums">
            {ips.map((ip) => (
              <span key={ip}>{ip}</span>
            ))}
          </span>
        )
      }
      case 'changes': {
        // "3 changes" (IP and location changes recorded) as a badge; none or not counted yet stays muted.
        const count = Number.parseInt(text, 10)
        if (!Number.isFinite(count) || count <= 0) {
          return (
            <span className="text-[11px] text-muted-foreground">
              {text === '—' ? '—' : 'No changes'}
            </span>
          )
        }
        return (
          <span className="rounded-full border border-amber/30 bg-amber/10 px-2 py-0.5 text-[11px] font-semibold whitespace-nowrap text-amber">
            {count} {count === 1 ? 'Change' : 'Changes'}
          </span>
        )
      }
      case 'flag':
        return <CountryFlag code={text} name={asText(row.country)} />
      case 'indicator':
        return <IndicatorIcon field={field} text={text} tone={asText(row[`${field}Tone`])} />
      case 'similarity': {
        // Look-alike similarity: the higher, the more dangerous (red), unlike a trust score.
        if (value === null || value === undefined || value === '') return <span>—</span>
        return <ScoreGauge value={Math.max(0, Math.min(100, Number(value) || 0))} />
      }
      case 'lookalike': {
        // A look-alike domain, opened in a new tab on purpose (it may be a phishing site): no referrer, no handle
        // back to this page, and the warning in the tooltip. Unicode names link to their punycode form.
        const href = hostLink(/\((xn--[^)\s]+)\)$/.exec(text)?.[1] ?? text)
        return href ? (
          <a
            href={href}
            target="_blank"
            rel="noopener noreferrer nofollow"
            title={`Open ${href} in a new tab – it may be a phishing site`}
            aria-label={`${text} (opens the look-alike site in a new tab)`}
            className="group inline-flex items-center gap-1 font-sans text-[13px] font-bold tracking-tight text-foreground underline-offset-2 hover:underline"
          >
            {text}
            <ExternalLink
              className="size-3 shrink-0 opacity-60 group-hover:opacity-100"
              aria-hidden="true"
            />
          </a>
        ) : (
          <span
            className="font-sans text-[13px] font-bold tracking-tight text-foreground"
            title={text}
          >
            {text}
          </span>
        )
      }
      case 'verdict':
        return <VerdictBadge text={text} tone={asText(row[`${field}Tone`])} />
      case 'check':
        return <CheckPill text={text} tone={asText(row[`${field}Tone`])} />
      case 'record':
        return (
          <code
            className="block max-w-[26rem] truncate rounded-md border border-border bg-surface-2 px-2 py-1 font-mono text-[11px]"
            title={text}
          >
            {text}
          </code>
        )
      case 'actions':
        return (
          <span className="flex items-center justify-end gap-1.5">
            {takedown && actions.onTakedown && (
              <button
                type="button"
                onClick={actions.onTakedown}
                disabled={readOnly}
                className="inline-flex h-8 items-center gap-1.5 rounded-lg border border-border bg-surface px-3 text-[12px] font-semibold text-foreground shadow-xs transition duration-150 hover:-translate-y-px hover:border-critical/50 hover:bg-critical/10 hover:text-critical hover:shadow-md focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-critical/40 active:translate-y-0 disabled:pointer-events-none disabled:opacity-50"
                aria-label={`Request takedown for ${row.id}`}
              >
                <ShieldOff className="size-3.5" aria-hidden="true" />
                Takedown
              </button>
            )}
            {actions.onComments && (
              <button
                type="button"
                onClick={actions.onComments}
                aria-label={`Comments for ${row.id}`}
                title="Comments & History"
                className="group/comment relative grid size-8 place-items-center rounded-lg border border-transparent text-muted-foreground transition duration-200 hover:-translate-y-px hover:border-primary/30 hover:bg-primary/10 hover:text-primary hover:shadow-sm focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40 active:translate-y-0 active:scale-90"
              >
                <MessageSquare
                  className="size-4 transition-transform duration-200 group-hover/comment:scale-110"
                  aria-hidden="true"
                />
                {commentCount > 0 && (
                  <span className="badge-pop absolute -right-1 -top-1 grid h-4 min-w-4 place-items-center rounded-full bg-primary px-1 text-[9px] font-bold tabular-nums text-primary-foreground ring-2 ring-card">
                    {commentCount > 99 ? '99+' : commentCount}
                  </span>
                )}
              </button>
            )}
          </span>
        )
      case 'strongText':
        // A finding's title in bold (App Misconfiguration); its category is the line below.
        return <span className="font-semibold text-foreground">{text}</span>
      case 'text':
      default:
        return <span>{text}</span>
    }
  }
}

const checkToneClass: Record<string, string> = {
  good: 'border-emerald/30 bg-emerald/10 text-emerald',
  warn: 'border-amber/30 bg-amber/10 text-amber',
  bad: 'border-critical/30 bg-critical/10 text-critical',
  neutral: 'border-border bg-surface-2 text-muted-foreground',
}

/** Result of one check (SPF "Hard fail", MTA-STS "None" …) as a coloured pill. */
/**
 * BIMI logo in the table, like the country flag: the image itself, clicking it opens the logo file in a new tab.
 * The scan stores small logos as an SVG data: URI (shown in an img, where SVG never runs script); rows scanned before
 * that load the logo from its https address, with an image icon if it cannot be shown.
 */
function BimiLogo({
  href,
  image,
  domain,
}: {
  href: string | null
  image: string | null
  domain: string
}) {
  const [failed, setFailed] = useState(false)
  const src = image ?? href
  const picture =
    src && !failed ? (
      <img
        src={src}
        alt={`BIMI logo of ${domain}`}
        loading="lazy"
        referrerPolicy="no-referrer"
        onError={() => setFailed(true)}
        className="size-10 rounded-md border border-border bg-white object-contain p-1 shadow-sm transition-transform group-hover:scale-110"
      />
    ) : (
      <span
        className="grid size-10 place-items-center rounded-md border border-border bg-surface-2 text-muted-foreground"
        aria-label={`BIMI logo of ${domain}`}
      >
        <ImageIcon className="size-4" aria-hidden="true" />
      </span>
    )
  return href ? (
    <a
      href={href}
      target="_blank"
      rel="noopener noreferrer"
      title="Open the logo in a new tab"
      onClick={(e) => e.stopPropagation()}
      className="group inline-flex"
    >
      {picture}
    </a>
  ) : (
    picture
  )
}

/**
 * BIMI mark certificate as a word button: "VMC Certificate" or "CMC Certificate" ("VMC / CMC Certificate" until
 * the next scan reads the type); clicking downloads / opens the certificate file in a new tab.
 */
function CertificateMedal({
  href,
  problem,
  kind,
}: {
  href: string
  problem: boolean
  kind: string | null
}) {
  const label = kind ? `${kind} Certificate` : 'VMC / CMC Certificate'
  return (
    <a
      href={href}
      target="_blank"
      rel="noopener noreferrer"
      title={
        problem ? `${label} has a problem – open the certificate` : `Open / download the ${label}`
      }
      onClick={(e) => e.stopPropagation()}
      className={cn(
        'inline-flex whitespace-nowrap rounded-xl border border-border bg-card px-3.5 py-1.5 text-[12px] font-medium shadow-sm transition-all hover:-translate-y-px hover:border-primary/40 hover:shadow-md',
        problem ? 'text-muted-foreground' : 'text-foreground',
      )}
    >
      {label}
    </a>
  )
}

export function CheckPill({ text, tone }: { text: string; tone: string }) {
  return (
    <span
      className={cn(
        'inline-block max-w-[min(16rem,100%)] truncate whitespace-nowrap rounded-full border px-2 py-0.5 align-middle text-[11px] font-semibold',
        checkToneClass[tone] ?? checkToneClass.neutral,
      )}
      title={text}
    >
      {text || '—'}
    </span>
  )
}

const verdictIcons = {
  good: ShieldCheck,
  bad: ShieldAlert,
  warn: ShieldHalf,
  neutral: ShieldQuestion,
} as const

const verdictColor = {
  good: 'text-emerald',
  bad: 'text-critical',
  warn: 'text-amber',
  neutral: 'text-muted-foreground',
} as const

/**
 * An icon-only status (no text, no box): the name shows in a tooltip above the icon on hover or keyboard focus,
 * and is the icon's accessible label, so the meaning never depends on colour or shape alone.
 */
function StatusIcon({
  icon: Icon,
  color,
  label,
}: {
  icon: LucideIcon
  color: string
  label: string
}) {
  return (
    <span
      className="group relative inline-flex rounded outline-none focus-visible:ring-2 focus-visible:ring-ring"
      tabIndex={0}
      role="img"
      aria-label={label}
    >
      <Icon className={cn('size-5 shrink-0', color)} aria-hidden="true" />
      <span
        className="pointer-events-none absolute bottom-full left-1/2 z-20 mb-1.5 -translate-x-1/2 whitespace-nowrap rounded-md border border-border bg-popover px-2 py-1 text-[11px] font-semibold text-popover-foreground opacity-0 shadow-lg transition-opacity duration-150 group-hover:opacity-100 group-focus-visible:opacity-100"
        aria-hidden="true"
      >
        <span className={color}>●</span> {label}
      </span>
    </span>
  )
}

const indicatorIcons: Record<string, LucideIcon> = { mx: Mail, site: Globe }
const indicatorNames: Record<string, string> = { mx: 'MX record', site: 'Website' }

/**
 * One check as a symbol (Domain Impersonation MX, Site): the icon comes from the column, the colour from the tone
 * (green = found, red = not found, grey = unknown) and the tooltip says only Yes or No (details are in the evidence).
 */
export function IndicatorIcon({
  field,
  text,
  tone,
}: {
  field: string
  text: string
  tone: string
}) {
  const Icon = indicatorIcons[field] ?? CircleHelp
  const color = tone ? toneTextClass(tone) : 'text-muted-foreground'
  const answer = text && text !== '—' ? text : 'Unknown'
  const label = indicatorNames[field] ? `${indicatorNames[field]}: ${answer}` : answer
  return (
    <span
      className="group relative inline-flex rounded outline-none focus-visible:ring-2 focus-visible:ring-ring"
      tabIndex={0}
      role="img"
      aria-label={label}
    >
      <Icon className={cn('size-5 shrink-0', color)} aria-hidden="true" />
      <span
        className="pointer-events-none absolute bottom-full left-1/2 z-20 mb-1.5 w-max max-w-xs -translate-x-1/2 rounded-md border border-border bg-popover px-2 py-1 text-[11px] font-semibold text-popover-foreground opacity-0 shadow-lg transition-opacity duration-150 group-hover:opacity-100 group-focus-visible:opacity-100"
        aria-hidden="true"
      >
        <span className={color}>●</span> {label}
      </span>
    </span>
  )
}

/** Overall verdict of a row (Spoof-protected, Spoofable, Partial protection, Unverified) as a shield icon. */
export function VerdictBadge({ text, tone }: { text: string; tone: string }) {
  const key = (tone in verdictIcons ? tone : 'neutral') as keyof typeof verdictIcons
  return <StatusIcon icon={verdictIcons[key]} color={verdictColor[key]} label={text || 'Unknown'} />
}

/** WHOIS privacy: open eye = enabled (green), crossed-out eye = disabled (red), question mark = unknown. */
export function PrivacyIcon({ value }: { value: string }) {
  if (value === 'Enabled') {
    return (
      <StatusIcon
        icon={Eye}
        color="text-emerald"
        label="WHOIS privacy enabled – registrant details hidden"
      />
    )
  }
  if (value === 'Disabled') {
    return (
      <StatusIcon
        icon={EyeOff}
        color="text-critical"
        label="WHOIS privacy disabled – registrant details public"
      />
    )
  }
  return (
    <StatusIcon icon={CircleHelp} color="text-muted-foreground" label="WHOIS privacy unknown" />
  )
}

/** Match level of an AI Score: 85+ critical, 70+ high, 50+ medium, below that low. */
function scoreLevel(value: number): { label: string; color: string } {
  if (value >= 85) return { label: 'Critical match', color: 'var(--critical)' }
  if (value >= 70) return { label: 'High match', color: 'var(--high)' }
  if (value >= 50) return { label: 'Medium match', color: 'var(--amber)' }
  return { label: 'Low match', color: 'var(--muted-foreground)' }
}

/**
 * AI Score of a look-alike as a ring gauge only (the arc fills to the score, coloured by the match level), the score in
 * the middle; the match level is in the hover tooltip.
 */
export function ScoreGauge({ value }: { value: number }) {
  const { label, color } = scoreLevel(value)
  const radius = 15
  const circumference = 2 * Math.PI * radius
  const tooltip = `AI Score ${value}% · ${label}`
  return (
    <span
      className="group relative inline-flex items-center gap-2 rounded outline-none focus-visible:ring-2 focus-visible:ring-ring"
      tabIndex={0}
      role="img"
      aria-label={tooltip}
    >
      <span
        className="relative inline-flex size-9 shrink-0 items-center justify-center"
        aria-hidden="true"
      >
        <svg viewBox="0 0 36 36" className="absolute inset-0 size-9 -rotate-90">
          <circle cx="18" cy="18" r={radius} fill="none" stroke="var(--border)" strokeWidth="3" />
          <circle
            cx="18"
            cy="18"
            r={radius}
            fill="none"
            stroke={color}
            strokeWidth="3"
            strokeLinecap="round"
            strokeDasharray={`${(value / 100) * circumference} ${circumference}`}
          />
        </svg>
        <span className="font-mono text-[10.5px] font-bold tabular-nums" style={{ color }}>
          {value}
        </span>
      </span>
      <span
        className="pointer-events-none absolute bottom-full left-1/2 z-20 mb-1.5 w-max max-w-xs -translate-x-1/2 rounded-md border border-border bg-popover px-2 py-1 text-[11px] font-semibold text-popover-foreground opacity-0 shadow-lg transition-opacity duration-150 group-hover:opacity-100 group-focus-visible:opacity-100"
        aria-hidden="true"
      >
        {tooltip}
      </span>
    </span>
  )
}
