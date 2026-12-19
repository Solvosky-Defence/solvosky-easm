import { ClipboardList, ExternalLink } from 'lucide-react'
import { Skeleton } from '../../components/ui/Skeleton'
import { CheckPill } from './cells'
import { CveList, cveIds } from './CveList'
import { useFindingHistory } from './findings-api'
import { evidenceLink } from './text'

/** One evidence card as stored by the scanners (Mail Defense, Tech Fingerprint). */
export interface MailCheck {
  name: string
  status: string
  tone: string
  lines: string[]
  records: string[]
  recommendation: string
  /** CVE numbers the card is about (Library Scanner); empty elsewhere. */
  cves: string[]
}

/** An address on many blacklists has one card per detection. */
const MAX_CARDS = 50
const MAX_LINES = 30

/** Reads the cards from the finding evidence; anything unexpected is dropped (all values shown as plain text). */
export function readChecks(evidence: Record<string, unknown> | null | undefined): MailCheck[] {
  const raw = evidence?.checks
  if (!Array.isArray(raw)) return []
  const strings = (value: unknown) =>
    Array.isArray(value)
      ? value.filter((v): v is string => typeof v === 'string').slice(0, MAX_LINES)
      : []
  const text = (value: unknown) => (typeof value === 'string' ? value : '')
  return raw
    .filter((c): c is Record<string, unknown> => !!c && typeof c === 'object')
    .slice(0, MAX_CARDS)
    .map((c) => ({
      name: text(c.name),
      status: text(c.status),
      tone: text(c.tone),
      lines: strings(c.lines),
      records: strings(c.records),
      recommendation: text(c.recommendation),
      cves: cveIds(c.cves),
    }))
    .filter((c) => c.name.length > 0)
}

/**
 * Expanded row of the evidence-based tables (Mail Defense, Tech Fingerprint): one card per check or technology with
 * the result, what was found, the current record / evidence and the recommendation – from the finding's last scan.
 */
export function EvidenceDetails({
  findingId,
  source = 'DNS evidence',
  layout = 'cards',
  impact,
}: {
  findingId: string
  /** Shown after "Security findings", e.g. "DNS evidence" or "Scan evidence". */
  source?: string
  /**
   * cards: one card per check (Mail Defense, Tech Fingerprint). table: one table row per check with the result, what was
   * found, the evidence and the recommendation side by side (Surface Intelligence).
   */
  layout?: 'cards' | 'table'
  /** What the finding means for the site (Header Health), shown as its own column of the table layout. */
  impact?: string
}) {
  const { data, isLoading, error } = useFindingHistory(findingId)

  if (isLoading) {
    return (
      <div className="grid gap-3 md:grid-cols-3">
        {[0, 1, 2].map((i) => (
          <Skeleton key={i} className="h-40 w-full" />
        ))}
      </div>
    )
  }
  if (error) {
    return <p className="text-[12px] text-muted-foreground">The details could not be loaded.</p>
  }

  const checks = readChecks(data?.evidence)
  const rawSummary = data?.evidence?.summary
  const summary = typeof rawSummary === 'string' ? rawSummary : null
  if (checks.length === 0) {
    return (
      <p className="text-[12px] text-muted-foreground">
        No details yet – they appear after the next scan.
      </p>
    )
  }

  if (layout === 'table') {
    return <EvidenceTable checks={checks} source={source} summary={summary} impact={impact} />
  }

  return (
    <section aria-label="Security findings">
      <header className="mb-3 flex flex-wrap items-baseline gap-x-3 gap-y-1">
        <h3 className="text-[12px] font-semibold uppercase tracking-wider text-foreground">
          Security findings
        </h3>
        <span className="text-[11px] text-muted-foreground">
          {source}
          {summary ? ` · ${summary}` : ''}
        </span>
      </header>
      <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
        {checks.map((check) => (
          <article
            key={check.name}
            className="flex min-w-0 flex-col gap-2.5 rounded-lg border border-border bg-surface p-3.5"
          >
            <div className="flex items-center justify-between gap-2">
              <h4 className="text-[13px] font-bold text-foreground">{check.name}</h4>
              <CheckPill text={check.status} tone={check.tone} />
            </div>
            {check.lines.length > 0 && (
              <ul className="space-y-1 text-[12px] leading-snug text-muted-foreground">
                {check.lines.map((line, i) => (
                  <li key={i} className="break-words">
                    <EvidenceLine line={line} />
                  </li>
                ))}
              </ul>
            )}
            {check.records.length > 0 && (
              <div>
                <p className="mb-1 text-[10px] font-semibold uppercase tracking-wider text-muted-foreground">
                  Evidence
                </p>
                <div className="space-y-1.5">
                  {check.records.map((record, i) => (
                    <pre
                      key={i}
                      className="max-h-40 overflow-auto whitespace-pre-wrap break-all rounded-md border border-border bg-surface-2 px-2.5 py-1.5 font-mono text-[11px] text-foreground"
                    >
                      {record}
                    </pre>
                  ))}
                </div>
              </div>
            )}
            {check.recommendation && (
              <div className="mt-auto rounded-md border border-primary/20 bg-primary/5 px-2.5 py-2">
                <p className="mb-0.5 text-[10px] font-semibold uppercase tracking-wider text-primary">
                  Recommendation
                </p>
                <p className="text-[12px] leading-snug text-foreground">{check.recommendation}</p>
              </div>
            )}
          </article>
        ))}
      </div>
    </section>
  )
}

type TableHeader =
  'Check' | 'Result' | 'CVE ID' | 'What was found' | 'Impact' | 'Evidence' | 'Recommendation'

/** Column widths (%) of the evidence table, for the columns it shows. */
const WIDTHS: Record<TableHeader, number> = {
  Check: 15,
  Result: 10,
  'CVE ID': 13,
  'What was found': 26,
  Impact: 22,
  Evidence: 18,
  Recommendation: 18,
}

/**
 * The columns shown: CVE ID only when a check names CVEs, Impact only when the finding has one (Header Health),
 * Evidence only when a check has some.
 */
export function tableHeaders(
  withCves: boolean,
  withEvidence: boolean,
  withImpact = false,
): TableHeader[] {
  return (
    [
      'Check',
      'Result',
      'CVE ID',
      'What was found',
      'Impact',
      'Evidence',
      'Recommendation',
    ] as TableHeader[]
  ).filter(
    (h) =>
      (h !== 'CVE ID' || withCves) &&
      (h !== 'Evidence' || withEvidence) &&
      (h !== 'Impact' || withImpact),
  )
}

/**
 * The same evidence as a table: one row per check, columns as in the results table above it. The Evidence column is
 * left out when no check has any (a clean IP Reputation result); the CVE ID column appears only when a check names
 * CVEs (Library Scanner).
 */
function EvidenceTable({
  checks,
  source,
  summary,
  impact,
}: {
  checks: MailCheck[]
  source: string
  summary: string | null
  impact?: string
}) {
  const withEvidence = checks.some((check) => check.records.length > 0)
  const withCves = checks.some((check) => check.cves.length > 0)
  const shownImpact = impact?.trim() ?? ''
  const headers = tableHeaders(withCves, withEvidence, shownImpact.length > 0)
  const shown = headers.reduce((sum, h) => sum + WIDTHS[h], 0)
  return (
    <section
      aria-label="Finding details"
      className="overflow-hidden rounded-xl border border-border bg-card shadow-sm"
    >
      <header className="flex flex-wrap items-center gap-3 border-b border-border bg-surface-2/60 px-4 py-2.5">
        <span className="grid size-7 shrink-0 place-items-center rounded-lg bg-primary/10 text-primary">
          <ClipboardList className="size-3.5" aria-hidden="true" />
        </span>
        <div className="min-w-0">
          <h3 className="text-[13px] font-semibold text-foreground">Finding details</h3>
          <p className="text-[11px] text-muted-foreground">{source} from the last scan</p>
        </div>
        {summary && (
          <span className="ml-auto max-w-[28rem] truncate rounded-full border border-border bg-surface px-2.5 py-0.5 text-[11px] font-medium text-foreground">
            {summary}
          </span>
        )}
      </header>
      <div className="overflow-x-auto">
        <table className="w-full min-w-[860px] table-fixed text-left text-[12px]">
          <colgroup>
            {headers.map((h) => (
              <col key={h} style={{ width: `${(WIDTHS[h] / shown) * 100}%` }} />
            ))}
          </colgroup>
          <thead className="bg-surface-2">
            <tr className="border-b border-border text-[11px] uppercase tracking-wider text-muted-foreground">
              {headers.map((h) => (
                <th key={h} scope="col" className="px-4 py-2 font-semibold">
                  {h}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {checks.map((check) => (
              <tr key={check.name} className="border-b border-border/60 align-top last:border-b-0">
                <th scope="row" className="px-4 py-3 text-[12.5px] font-semibold text-foreground">
                  <span className="break-words">{check.name}</span>
                </th>
                <td className="px-4 py-3">
                  <CheckPill text={check.status} tone={check.tone} />
                </td>
                {withCves && (
                  <td className="px-4 py-3">
                    <CveList ids={check.cves} />
                  </td>
                )}
                <td className="px-4 py-3 text-muted-foreground">
                  {check.lines.length > 0 ? (
                    <ul className="space-y-1 leading-snug">
                      {check.lines.map((line, i) => (
                        <li key={i} className="break-words">
                          <EvidenceLine line={line} />
                        </li>
                      ))}
                    </ul>
                  ) : (
                    '—'
                  )}
                </td>
                {shownImpact && (
                  <td className="px-4 py-3 leading-snug text-foreground">{shownImpact}</td>
                )}
                {withEvidence && (
                  <td className="px-4 py-3">
                    {check.records.length > 0 ? (
                      <div className="space-y-1.5">
                        {check.records.map((record, i) => (
                          <code
                            key={i}
                            className="block max-h-32 overflow-auto whitespace-pre-wrap break-all rounded-md border border-border bg-surface-2 px-2 py-1 font-mono text-[11px] text-foreground"
                          >
                            {record}
                          </code>
                        ))}
                      </div>
                    ) : (
                      <span className="text-muted-foreground">—</span>
                    )}
                  </td>
                )}
                <td className="px-4 py-3 leading-snug text-foreground">
                  {check.recommendation || <span className="text-muted-foreground">—</span>}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  )
}

/** One evidence line; a portal's login address is a link that opens in a new tab (no referrer). */
function EvidenceLine({ line }: { line: string }) {
  const link = evidenceLink(line)
  if (!link) return <>{line}</>
  return (
    <>
      {link.label}:{' '}
      <a
        href={link.url}
        target="_blank"
        rel="noopener noreferrer nofollow"
        title={`Open ${link.url} in a new tab`}
        className="inline-flex items-center gap-1 font-mono font-semibold text-foreground underline underline-offset-2"
      >
        {link.url}
        <ExternalLink className="size-3 shrink-0" aria-hidden="true" />
      </a>
    </>
  )
}
