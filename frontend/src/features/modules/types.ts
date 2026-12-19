import type { Accent } from '../../config/module-icons'

/** The four severity levels used in every module. */
export type Severity = 'critical' | 'high' | 'medium' | 'low'

/** Triage states a user can set on a result (same set on every module table). */
export const FINDING_STATUSES = ['Open', 'Fixed', 'Accept Risk', 'False Positive'] as const
export type FindingStatus = (typeof FINDING_STATUSES)[number]

/**
 * How a cell is shown. Each kind has one fixed look so every module table is formatted the same way:
 * - id: cyan monospace alert ID          - mono / monoStrong: IPs, ports, hashes
 * - text / muted / longText: plain text   - domain: monospace host name
 * - severity: coloured pill with a dot    - status: coloured triage select
 * - date: monospace date                  - score: bar + "n/100"
 * - tags: small chips                     - masked: masked secret (never the raw value)
 * - grade: A/B/C/F letter                 - days: days left, coloured by urgency
 * - blacklist: "✓ Clean" or "n detected"  - ssl: Secure / Insecure
 * - record: DNS record value in a code box - actions: comments / history button
 * - check: result pill (Email Security), coloured by the row's `<key>Tone` (good / warn / bad / neutral)
 * - privacy: WHOIS privacy as an eye icon (hidden / public) with a tooltip
 * - verdict: overall verdict with a shield icon (Spoof-protected / Spoofable …), coloured the same way
 * - hostList: host names stacked one per line as small mono chips ("Unknown" when none was found)
 * - liveState: subdomain state as a signal icon – green with a tick (Active / New), dark with a red badge (Inactive)
 * - portalPath: admin address in blue (a link to the real login page) with the portal's name as a violet chip
 */
export const CELL_KINDS = [
  'id',
  'mono',
  'monoStrong',
  'text',
  'muted',
  'longText',
  'domain',
  'severity',
  'status',
  'date',
  'score',
  'tags',
  'techTags',
  'lifecycle',
  'portProtocol',
  'strongText',
  'bimiLogo',
  'bimiCert',
  'masked',
  'grade',
  'days',
  'blacklist',
  'ssl',
  'record',
  'actions',
  'expiry',
  'check',
  'verdict',
  'privacy',
  'hostList',
  'portalPath',
  'liveState',
  'indicator',
  'similarity',
  'lookalike',
  'flag',
  'ipList',
  'changes',
] as const

export type CellKind = (typeof CELL_KINDS)[number]

export interface ColumnSpec {
  /** Field name in the row (and, in Phase F, the API sort/filter key). */
  key: string
  header: string
  kind: CellKind
  /** Column can be hidden from the "Visible columns" menu. */
  optional?: boolean
  /** Header can be clicked to sort (default: every column except actions). */
  sortable?: boolean
  /** Row field shown as a small grey line under the value (e.g. a description or the full URL). */
  subKey?: string
  /** Presentation-only look kept with the built-in layout, used instead of the API column's kind. */
  look?: CellKind
}

export interface KpiSpec {
  label: string
  hint?: string
  accent: Accent
  /** How the value is worked out from the rows (when the API has no summary yet). */
  measure:
    | { type: 'count' }
    | { type: 'severity'; values: Severity[] }
    | { type: 'status'; values: FindingStatus[] }
    | { type: 'distinct'; key: string }
    | { type: 'where'; key: string; equals: string }
}

export interface ChartSpec {
  title: string
  subtitle?: string
  /** line = count per value of `groupBy` in ascending order (use a date field for a timeline). */
  kind: 'donut' | 'bar' | 'line'
  /** Row field to group by ("severity", "status" or any column key). */
  groupBy: string
}

export interface ModuleViewSpec {
  /** Alert ID prefix of the sub-module, e.g. "AS-SD" → AS-SD-2612-0001. */
  idPrefix: string
  kpis: KpiSpec[]
  charts: ChartSpec[]
  table: {
    title: string
    subtitle?: string
    searchPlaceholder: string
    columns: ColumnSpec[]
    /** Standard end columns this table leaves out (e.g. WHOIS Discovery has no Severity or Status). */
    omitEnd?: ('severity' | 'status')[]
    /** Rows can be sent for takedown (impersonation, fake sites, rogue apps, social profiles). */
    takedown?: boolean
  }
}

export type ResultRow = Record<string, string | number | string[]> & {
  id: string
  severity: Severity
  status: FindingStatus
}

/** One entry in a result's Comments & History list. */
export interface RowActivity {
  at: string
  kind: 'comment' | 'status' | 'takedown'
  text: string
}
